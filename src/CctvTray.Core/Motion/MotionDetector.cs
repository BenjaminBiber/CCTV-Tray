namespace CctvTray.Core.Motion;

/// <summary>
/// Bilddifferenz-Detektor für Grau-Frames 320×180 (specs/003 plan.md › MotionDetector): 3×3-Box-Blur,
/// Differenz gegen ein exponentiell gemitteltes Hintergrundmodell, Ignorier-Zonen, Lichtwechsel-Schutz,
/// Mindestfläche je 8-zusammenhängender Region geänderter Pixel (verstreutes Rauschen zählt nicht), Schneefilter: eine
/// Region zählt nur, wenn sie zu einer Region des vorherigen Frames passt (<see cref="MotionRegion.Matches"/>) oder
/// mindestens <see cref="LargeAreaFraction"/> groß ist; bei Niederschlag gilt vorübergehend eine größere Mindestfläche
/// (<see cref="PrecipitationMinAreaFraction"/>). Start nach 2 Frames mit gezählter Region, Ende nach 5 s ohne. Deterministisch; nach dem Konstruktor
/// keine Allokation pro Frame. Nicht threadsicher.
/// </summary>
public sealed class MotionDetector
{
    /// <summary>Breite eines Analyse-Frames.</summary>
    public const int FrameWidth = 320;

    /// <summary>Höhe eines Analyse-Frames.</summary>
    public const int FrameHeight = 180;

    /// <summary>Bytes pro Frame (8 bit Grau).</summary>
    public const int FrameSize = FrameWidth * FrameHeight;

    /// <summary>Lernrate des Hintergrundmodells ohne Bewegung.</summary>
    public const double IdleAlpha = 0.05;

    /// <summary>Lernrate des Hintergrundmodells während einer Bewegung.</summary>
    public const double ActiveAlpha = 0.01;

    /// <summary>Ab diesem Anteil geänderter Fläche gilt ein Frame als Lichtwechsel.</summary>
    public const double LightChangeFraction = 0.6;

    /// <summary>Frames in Folge über der Schwelle bis <see cref="MotionTransition.MotionStarted"/>.</summary>
    public const int FramesToStart = 2;

    /// <summary>Höchstzahl ausgewerteter Regionen je Bild (die größten).</summary>
    public const int MaxRegions = 32;

    /// <summary>Ab diesem Flächenanteil zählt eine Region auch ohne Überlappung mit dem vorherigen Bild.</summary>
    public const double LargeAreaFraction = 0.03;

    /// <summary>Größte Änderung eines Hintergrundpixels je Bild (Grauwerte).</summary>
    public const float MaxBackgroundStep = 1f;

    /// <summary>Ab so vielen Regionen über der Mindestfläche in einem Bild gilt Niederschlag (Schnee, Regen).</summary>
    public const int PrecipitationRegions = 8;

    /// <summary>Mindestfläche, solange Niederschlag erkannt ist (gilt nur, wenn die Empfindlichkeit feiner ist).</summary>
    public const double PrecipitationMinAreaFraction = 0.005;

    /// <summary>So lange gilt Niederschlag nach dem letzten Bild mit vielen Regionen.</summary>
    public static readonly TimeSpan PrecipitationHold = TimeSpan.FromSeconds(10);

    /// <summary>Aufwärmphase nach Start, Reset oder Lichtwechsel.</summary>
    public static readonly TimeSpan WarmUp = TimeSpan.FromSeconds(3);

    /// <summary>Ruhezeit bis <see cref="MotionTransition.MotionEnded"/>.</summary>
    public static readonly TimeSpan EndAfter = TimeSpan.FromSeconds(5);

    private readonly float[] _background = new float[FrameSize];
    private readonly byte[] _blurred = new byte[FrameSize];
    private readonly bool[] _changed = new bool[FrameSize];
    private int[] _labelsNow = new int[FrameSize];
    private int[] _labelsBefore = new int[FrameSize];
    private readonly int[] _stack = new int[FrameSize];
    private readonly int[] _pixels = new int[FrameSize];
    private readonly byte[][] _warmFrames = [new byte[FrameSize], new byte[FrameSize], new byte[FrameSize], new byte[FrameSize], new byte[FrameSize]];
    private readonly byte[] _median = new byte[5];
    private readonly byte[] _raw = new byte[FrameSize];
    private int _warmCount;
    private readonly Lock _sync = new();
    private MotionRegion[] _current = new MotionRegion[MaxRegions];
    private MotionRegion[] _previous = new MotionRegion[MaxRegions];
    private int _currentCount;
    private int _previousCount;
    private bool _previousCandidates;
    private ZoneMask _mask;
    private int _evaluated;
    private SensitivityProfile _profile;

    private bool _initialized;
    private TimeSpan _warmUpUntil;
    private TimeSpan _precipitationUntil = TimeSpan.MinValue;
    private bool _active;
    private int _aboveInRow;
    private TimeSpan _lastAbove;

    /// <summary>Erzeugt einen Detektor.</summary>
    /// <param name="sensitivity">Empfindlichkeit 1–10.</param>
    /// <param name="mask">Ignorier-Zonen; <c>null</c> = keine.</param>
    public MotionDetector(int sensitivity, ZoneMask? mask = null)
    {
        _profile = SensitivityProfile.For(sensitivity);
        _mask = mask ?? new ZoneMask(null);
        if (_mask.Width != FrameWidth || _mask.Height != FrameHeight)
        {
            throw new ArgumentException($"Die Maske muss {FrameWidth}×{FrameHeight} groß sein.", nameof(mask));
        }

        _evaluated = FrameSize - _mask.IgnoredCount;
    }

    /// <summary>Schwellen, mit denen der Detektor arbeitet.</summary>
    public SensitivityProfile Profile
    {
        get
        {
            lock (_sync)
            {
                return _profile;
            }
        }
    }

    /// <summary>Läuft gerade eine Bewegung?</summary>
    public bool IsActive => _active;

    /// <summary>
    /// Verwirft das Hintergrundmodell, z. B. nach einer Diskontinuität im Stream. Der nächste Frame baut es neu auf,
    /// danach folgt die Aufwärmphase. Eine laufende Bewegung endet ohne eigene Meldung.
    /// </summary>
    public void Reset()
    {
        _initialized = false;
        _active = false;
        _aboveInRow = 0;
        _previousCount = 0;
        _previousCandidates = false;
        Array.Clear(_labelsBefore);
    }

    /// <summary>Analysiert einen Frame.</summary>
    /// <param name="frame">Grauwerte zeilenweise, genau <see cref="FrameSize"/> Bytes.</param>
    /// <param name="timestamp">Zeitstempel des Frames (monoton steigend, beliebiger Nullpunkt).</param>
    /// <returns>Ergebnis des Frames.</returns>
    public MotionFrameResult Process(ReadOnlySpan<byte> frame, TimeSpan timestamp)
    {
        lock (_sync)
        {
            return ProcessLocked(frame, timestamp);
        }
    }

    /// <summary>
    /// Setzt Empfindlichkeit und Ignorier-Zonen neu, ohne das Hintergrundmodell zu verwerfen (Änderung im Kameradialog
    /// wirkt ohne Neustart). Darf von einem anderen Thread als <see cref="Process"/> kommen.
    /// </summary>
    /// <param name="sensitivity">Empfindlichkeit 1–10.</param>
    /// <param name="mask">Ignorier-Zonen; <c>null</c> = keine.</param>
    public void Configure(int sensitivity, ZoneMask? mask)
    {
        var newMask = mask ?? new ZoneMask(null);
        if (newMask.Width != FrameWidth || newMask.Height != FrameHeight)
        {
            throw new ArgumentException($"Die Maske muss {FrameWidth}×{FrameHeight} groß sein.", nameof(mask));
        }

        lock (_sync)
        {
            _profile = SensitivityProfile.For(sensitivity);
            _mask = newMask;
            _evaluated = FrameSize - _mask.IgnoredCount;
        }
    }

    private MotionFrameResult ProcessLocked(ReadOnlySpan<byte> frame, TimeSpan timestamp)
    {
        if (frame.Length != FrameSize)
        {
            throw new ArgumentException($"Ein Frame muss {FrameSize} Bytes groß sein.", nameof(frame));
        }

        Blur(frame, _blurred);
        frame.CopyTo(_raw);

        if (!_initialized)
        {
            Rebuild(timestamp);
            return new MotionFrameResult(false, 0, null, MotionTransition.None, false, true);
        }

        var threshold = _profile.PixelThreshold;
        var changed = 0;
        for (var i = 0; i < FrameSize; i++)
        {
            var hit = !_mask.IsIgnored(i) && Math.Abs(_blurred[i] - _background[i]) >= threshold;
            _changed[i] = hit;
            if (hit)
            {
                changed++;
            }
        }

        var total = _evaluated == 0 ? 0 : changed / (double)_evaluated;

        if (total > LightChangeFraction)
        {
            var wasActive = _active;
            Reset();
            Rebuild(timestamp);
            return new MotionFrameResult(
                false, total, null, wasActive ? MotionTransition.MotionEnded : MotionTransition.None, true, true);
        }

        var minCount = _profile.MinAreaFraction * _evaluated;
        Array.Clear(_labelsNow);
        var (largest, minX, minY, maxX, maxY) = FindRegions(minCount);
        var fraction = _evaluated == 0 ? 0 : largest / (double)_evaluated;
        ApplyPrecipitation(timestamp);
        var (counted, matched) = Evaluate(timestamp >= _warmUpUntil);
        (_previous, _current) = (_current, _previous);
        (_labelsBefore, _labelsNow) = (_labelsNow, _labelsBefore);
        _previousCount = _currentCount;
        var previousCounts = _previousCandidates;
        _previousCandidates = timestamp >= _warmUpUntil && _currentCount > 0;

        if (timestamp < _warmUpUntil)
        {
            WarmUpBackground();
        }
        else
        {
            UpdateBackground(_active ? ActiveAlpha : IdleAlpha);
        }

        MotionBox? box = largest == 0
            ? null
            : new MotionBox(
                minX / (double)FrameWidth,
                minY / (double)FrameHeight,
                (maxX - minX + 1) / (double)FrameWidth,
                (maxY - minY + 1) / (double)FrameHeight);

        if (timestamp < _warmUpUntil)
        {
            return new MotionFrameResult(false, fraction, box, MotionTransition.None, false, true);
        }

        var transition = MotionTransition.None;
        if (counted)
        {
            // Eine Überlappung belegt auch das vorherige Bild: Region dort war schon über der Mindestfläche.
            if (matched && _aboveInRow == 0 && previousCounts)
            {
                _aboveInRow = 1;
            }

            _aboveInRow++;
            _lastAbove = timestamp;
            if (!_active && _aboveInRow >= FramesToStart)
            {
                _active = true;
                transition = MotionTransition.MotionStarted;
            }
        }
        else
        {
            _aboveInRow = 0;
            if (_active && timestamp - _lastAbove >= EndAfter)
            {
                _active = false;
                transition = MotionTransition.MotionEnded;
            }
        }

        return new MotionFrameResult(_active, fraction, box, transition, false, false);
    }

    /// <summary>
    /// Niederschlag (Entscheidung CCTV-F0006 O2): Liegen mindestens <see cref="PrecipitationRegions"/> Regionen über der
    /// Mindestfläche, gilt für <see cref="PrecipitationHold"/> eine Mindestfläche von wenigstens
    /// <see cref="PrecipitationMinAreaFraction"/>; kleinere Regionen fallen aus <see cref="_current"/> heraus.
    /// </summary>
    private void ApplyPrecipitation(TimeSpan timestamp)
    {
        if (_currentCount >= PrecipitationRegions)
        {
            _precipitationUntil = timestamp + PrecipitationHold;
        }

        if (timestamp >= _precipitationUntil || _profile.MinAreaFraction >= PrecipitationMinAreaFraction)
        {
            return;
        }

        var minCount = PrecipitationMinAreaFraction * _evaluated;
        while (_currentCount > 0 && _current[_currentCount - 1].Count < minCount)
        {
            _currentCount--;
        }
    }

    /// <summary>
    /// Zählt das Bild? Eine Region ab <see cref="LargeAreaFraction"/> zählt allein, sonst muss eine Region zu einer
    /// Region des vorherigen Bilds passen (<see cref="MotionRegion.Matches"/>) und die Spur so über
    /// <see cref="SensitivityProfile.TrackFrames"/> Bilder reichen. Merkt die Spurlänge je Region für das nächste Bild.
    /// </summary>
    /// <param name="track">Spuren fortsetzen? In der Aufwärmphase nicht, da der Hintergrund dort noch unfertig ist.</param>
    private (bool Counted, bool Matched) Evaluate(bool track)
    {
        var large = LargeAreaFraction * _evaluated;
        var counted = false;
        var matched = false;
        for (var c = 0; c < _currentCount; c++)
        {
            var region = _current[c];
            var length = 1;
            for (var p = 0; track && p < _previousCount; p++)
            {
                var before = _previous[p];
                if (before.Track >= length && region.Matches(before)
                    && PixelOverlap(region, before) >= MotionRegion.MinPixelOverlap * region.Count)
                {
                    length = before.Track + 1;
                }
            }

            _current[c] = region with { Track = track ? length : 0 };
            matched |= length >= _profile.TrackFrames;
            counted |= region.Count >= large;
        }

        return (counted || matched, matched);
    }

    /// <summary>Pixel von <paramref name="now"/>, die schon zu <paramref name="before"/> gehörten.</summary>
    private int PixelOverlap(MotionRegion now, MotionRegion before)
    {
        var overlap = 0;
        for (var y = Math.Max(now.MinY, before.MinY); y <= Math.Min(now.MaxY, before.MaxY); y++)
        {
            for (var x = Math.Max(now.MinX, before.MinX); x <= Math.Min(now.MaxX, before.MaxX); x++)
            {
                var i = (y * FrameWidth) + x;
                if (_labelsNow[i] == now.Label && _labelsBefore[i] == before.Label)
                {
                    overlap++;
                }
            }
        }

        return overlap;
    }

    /// <summary>
    /// Sucht per iterativem Flood-Fill alle 8-zusammenhängenden Regionen in <see cref="_changed"/>; besuchte Pixel
    /// werden dabei gelöscht. Die größten <see cref="MaxRegions"/> ab <paramref name="minCount"/> Pixeln landen
    /// absteigend in <see cref="_current"/>. Nutzt nur die vorab angelegten Puffer.
    /// </summary>
    /// <returns>Die größte Region überhaupt.</returns>
    private (int Count, int MinX, int MinY, int MaxX, int MaxY) FindRegions(double minCount)
    {
        _currentCount = 0;
        var label = 0;
        (int Count, int MinX, int MinY, int MaxX, int MaxY) best = (0, 0, 0, -1, -1);
        for (var start = 0; start < FrameSize; start++)
        {
            if (!_changed[start])
            {
                continue;
            }

            _changed[start] = false;
            var top = 0;
            _stack[top++] = start;
            int count = 0, minX = FrameWidth, minY = FrameHeight, maxX = -1, maxY = -1;
            while (top > 0)
            {
                var i = _stack[--top];
                _pixels[count] = i;
                var x = i % FrameWidth;
                var y = i / FrameWidth;
                count++;
                minX = Math.Min(minX, x);
                maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
                for (var ny = Math.Max(0, y - 1); ny <= Math.Min(FrameHeight - 1, y + 1); ny++)
                {
                    for (var nx = Math.Max(0, x - 1); nx <= Math.Min(FrameWidth - 1, x + 1); nx++)
                    {
                        var n = (ny * FrameWidth) + nx;
                        if (_changed[n])
                        {
                            _changed[n] = false;
                            _stack[top++] = n;
                        }
                    }
                }
            }

            if (count > best.Count)
            {
                best = (count, minX, minY, maxX, maxY);
            }

            if (count > 0 && count >= minCount)
            {
                // Label-Karte für die Pixel-Überlappung mit dem nächsten Bild.
                label++;
                for (var p = 0; p < count; p++)
                {
                    _labelsNow[_pixels[p]] = label;
                }

                Insert(new MotionRegion(count, minX, minY, maxX, maxY, label));
            }
        }

        return best;
    }

    private void Insert(MotionRegion region)
    {
        var pos = _currentCount;
        if (pos == MaxRegions)
        {
            if (_current[pos - 1].Count >= region.Count)
            {
                return;
            }

            pos--;
        }
        else
        {
            _currentCount++;
        }

        while (pos > 0 && _current[pos - 1].Count < region.Count)
        {
            _current[pos] = _current[pos - 1];
            pos--;
        }

        _current[pos] = region;
    }

    private void Rebuild(TimeSpan timestamp)
    {
        for (var i = 0; i < FrameSize; i++)
        {
            _background[i] = _blurred[i];
        }

        Array.Copy(_raw, _warmFrames[0], FrameSize);
        _warmCount = 1;
        _initialized = true;
        _active = false;
        _aboveInRow = 0;
        _previousCount = 0;
        _previousCandidates = false;
        Array.Clear(_labelsBefore);
        _warmUpUntil = timestamp + WarmUp;
    }

    /// <summary>
    /// Aufwärmphase: Hintergrund = Median je Pixel über die letzten bis zu 5 ungefilterten Bilder, danach geglättet.
    /// So bleiben Flocken der ersten Bilder nicht als stehende „Geister“ im Hintergrund, die der Schneefilter sonst als
    /// beständige Region zählt.
    /// </summary>
    private void WarmUpBackground()
    {
        Array.Copy(_raw, _warmFrames[_warmCount % _warmFrames.Length], FrameSize);
        _warmCount++;
        var n = Math.Min(_warmCount, _warmFrames.Length);
        for (var i = 0; i < FrameSize; i++)
        {
            for (var k = 0; k < n; k++)
            {
                var v = _warmFrames[k][i];
                var j = k;
                while (j > 0 && _median[j - 1] > v)
                {
                    _median[j] = _median[j - 1];
                    j--;
                }

                _median[j] = v;
            }

            _raw[i] = _median[n / 2];
        }

        Blur(_raw, _blurred);
        for (var i = 0; i < FrameSize; i++)
        {
            _background[i] = _blurred[i];
        }
    }

    private void UpdateBackground(double alpha)
    {
        var a = (float)alpha;
        for (var i = 0; i < FrameSize; i++)
        {
            // Schrittweite begrenzt: Flocken heben den Hintergrund kaum an und hinterlassen keine stehenden Geister.
            _background[i] += Math.Clamp((_blurred[i] - _background[i]) * a, -MaxBackgroundStep, MaxBackgroundStep);
        }
    }

    private static void Blur(ReadOnlySpan<byte> source, byte[] target)
    {
        for (var y = 0; y < FrameHeight; y++)
        {
            var y0 = Math.Max(0, y - 1);
            var y1 = Math.Min(FrameHeight - 1, y + 1);
            for (var x = 0; x < FrameWidth; x++)
            {
                var x0 = Math.Max(0, x - 1);
                var x1 = Math.Min(FrameWidth - 1, x + 1);
                int sum = 0, count = 0;
                for (var yy = y0; yy <= y1; yy++)
                {
                    var row = yy * FrameWidth;
                    for (var xx = x0; xx <= x1; xx++)
                    {
                        sum += source[row + xx];
                        count++;
                    }
                }

                target[(y * FrameWidth) + x] = (byte)((sum + (count / 2)) / count);
            }
        }
    }
}
