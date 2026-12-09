namespace CctvTray.Core.Motion;

/// <summary>
/// Plant den Videoclip eines Bewegungsereignisses aus den Segmenten, die an den Dekoder gehen (specs/003 plan.md ›
/// Clip-Aufzeichnung): Ohne Ereignis hält er so viele Segmente, dass sie mindestens <see cref="PreRoll"/> vor dem
/// zuletzt analysierten Bild abdecken (Vorlauf). Bei <see cref="Start"/> beginnt der Clip mit dem Segment, das diesen
/// Vorlauf abdeckt; bis <see cref="Stop"/> kommen die folgenden Segmente dazu, höchstens <see cref="MaxDuration"/>.
/// Eine Diskontinuität beendet den Clip vor dem neuen Segment. Die Zeiten sind Dekoder-Zeiten wie in
/// <see cref="SegmentTimeline"/> (Summe der <c>#EXTINF</c>-Dauern seit dem letzten <see cref="Reset"/>).
/// Gehalten werden höchstens <see cref="MaxDuration"/> plus ein Segment. Threadsicher.
/// </summary>
public sealed class ClipPlanner
{
    /// <summary>Standard-Vorlauf vor dem Bild, mit dem die Bewegung beginnt.</summary>
    public static readonly TimeSpan DefaultPreRoll = TimeSpan.FromSeconds(5);

    /// <summary>Standard-Höchstdauer eines Clips.</summary>
    public static readonly TimeSpan DefaultMaxDuration = TimeSpan.FromSeconds(60);

    private readonly List<(HlsSegment Segment, TimeSpan Start)> _held = [];
    private readonly Lock _lock = new();
    private TimeSpan _end;
    private TimeSpan _analyzed;
    private TimeSpan? _clipStart;
    private bool _recording;

    /// <summary>Erzeugt den Planer mit 5 s Vorlauf und 60 s Höchstdauer.</summary>
    public ClipPlanner()
        : this(DefaultPreRoll, DefaultMaxDuration)
    {
    }

    /// <summary>Erzeugt den Planer mit eigenen Grenzen.</summary>
    /// <param name="preRoll">Vorlauf vor dem Beginn der Bewegung.</param>
    /// <param name="maxDuration">Höchstdauer eines Clips.</param>
    public ClipPlanner(TimeSpan preRoll, TimeSpan maxDuration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(preRoll, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxDuration, TimeSpan.Zero);
        PreRoll = preRoll;
        MaxDuration = maxDuration;
    }

    /// <summary>Vorlauf vor dem Bild, mit dem die Bewegung beginnt.</summary>
    public TimeSpan PreRoll { get; }

    /// <summary>Höchstdauer eines Clips.</summary>
    public TimeSpan MaxDuration { get; }

    /// <summary>Gesamtdauer der gehaltenen Segmente.</summary>
    public TimeSpan HeldDuration
    {
        get
        {
            lock (_lock)
            {
                return _held.Aggregate(TimeSpan.Zero, (sum, e) => sum + e.Segment.Duration);
            }
        }
    }

    /// <summary>Sequenznummern der gehaltenen Segmente, älteste zuerst.</summary>
    public IReadOnlyList<long> HeldSequences
    {
        get
        {
            lock (_lock)
            {
                return [.. _held.Select(e => e.Segment.Sequence)];
            }
        }
    }

    /// <summary><c>true</c>, solange ein Clip aufgezeichnet wird (zwischen <see cref="Start"/> und Kappung bzw. <see cref="Stop"/>).</summary>
    public bool Recording
    {
        get
        {
            lock (_lock)
            {
                return _recording;
            }
        }
    }

    /// <summary>
    /// Hängt ein Segment an, das gerade an den Dekoder geht. Eine Diskontinuität beendet einen laufenden Clip vor
    /// diesem Segment und beginnt eine neue Zeitleiste; überschreitet der laufende Clip mit diesem Segment die
    /// Höchstdauer, endet er davor (gekappt).
    /// </summary>
    /// <param name="segment">Segment.</param>
    /// <returns>Ein dadurch fertiger Clip oder <c>null</c>.</returns>
    public ClipSegments? Add(HlsSegment segment)
    {
        ArgumentNullException.ThrowIfNull(segment);
        lock (_lock)
        {
            ClipSegments? done = null;
            if (segment.Discontinuity && _held.Count > 0)
            {
                done = _recording ? Collect(null) : null;
                ResetCore();
            }

            if (_recording && _clipStart is { } clipStart && _end - clipStart + segment.Duration > MaxDuration)
            {
                done = Collect(null) is { } capped ? capped with { Capped = true } : null;
            }

            _held.Add((segment, _end));
            _end += segment.Duration;
            Trim();
            return done;
        }
    }

    /// <summary>Meldet das zuletzt analysierte Bild; Segmente, die für den Vorlauf nicht mehr nötig sind, fallen weg.</summary>
    /// <param name="streamTime">Dekoder-Zeit des Bilds.</param>
    public void Observe(TimeSpan streamTime)
    {
        lock (_lock)
        {
            ObserveCore(streamTime);
        }
    }

    /// <summary>
    /// Beginnt einen Clip für eine Bewegung, die mit dem Bild bei <paramref name="streamTime"/> beginnt: erstes Segment
    /// ist das jüngste, das spätestens <see cref="PreRoll"/> davor beginnt, sonst das älteste gehaltene.
    /// Ein laufender Clip wird verworfen.
    /// </summary>
    /// <param name="streamTime">Dekoder-Zeit des auslösenden Bilds.</param>
    /// <returns>Dekoder-Zeit des Clipbeginns oder <c>null</c>, wenn kein Segment gehalten wird.</returns>
    public TimeSpan? Start(TimeSpan streamTime)
    {
        lock (_lock)
        {
            ObserveCore(streamTime);
            _recording = false;
            _clipStart = null;
            if (_held.Count == 0)
            {
                return null;
            }

            var target = streamTime - PreRoll;
            var chosen = _held[0].Start;
            foreach (var (_, start) in _held)
            {
                if (start <= target)
                {
                    chosen = start;
                }
            }

            _clipStart = chosen;
            _recording = true;
            Trim();
            return chosen;
        }
    }

    /// <summary>
    /// Beendet den Clip mit dem Segment, in dem das Bild bei <paramref name="streamTime"/> liegt (bzw. mit allen
    /// gehaltenen Segmenten bei <c>null</c>, z. B. vor einem Dekoder-Neustart). Danach gelten wieder die Regeln des Vorlaufs.
    /// </summary>
    /// <param name="streamTime">Dekoder-Zeit des letzten Bilds der Bewegung oder <c>null</c>.</param>
    /// <returns>Der Clip oder <c>null</c>, wenn keiner läuft oder er schon gekappt geliefert wurde.</returns>
    public ClipSegments? Stop(TimeSpan? streamTime)
    {
        lock (_lock)
        {
            if (streamTime is { } time)
            {
                ObserveCore(time);
            }

            var done = _recording ? Collect(streamTime) : null;
            _recording = false;
            Trim();
            return done;
        }
    }

    /// <summary>
    /// Zeit eines Analysebilds im Clip: Dekoder-Zeit minus Clipbeginn. Gilt auch nach dem Ende des Clips für dasselbe
    /// Ereignis, bis der nächste Clip beginnt oder <see cref="Reset"/> kommt.
    /// </summary>
    /// <param name="streamTime">Dekoder-Zeit des Bilds (Bildnummer × <see cref="MotionFfmpegArguments.FrameInterval"/>).</param>
    /// <returns>Zeit ab Clipbeginn oder <c>null</c>, wenn kein Clip begonnen wurde oder das Bild davor liegt.</returns>
    public TimeSpan? ClipTime(TimeSpan streamTime)
    {
        lock (_lock)
        {
            return _clipStart is { } start && streamTime >= start ? streamTime - start : null;
        }
    }

    /// <summary>Beginnt eine neue Zeitleiste (Dekoder-Neustart); gehaltene Segmente und ein laufender Clip werden verworfen.</summary>
    public void Reset()
    {
        lock (_lock)
        {
            ResetCore();
        }
    }

    private void ResetCore()
    {
        _held.Clear();
        _end = TimeSpan.Zero;
        _analyzed = TimeSpan.Zero;
        _clipStart = null;
        _recording = false;
    }

    private void ObserveCore(TimeSpan streamTime)
    {
        if (streamTime > _analyzed)
        {
            _analyzed = streamTime;
        }

        Trim();
    }

    private ClipSegments? Collect(TimeSpan? until)
    {
        _recording = false;
        if (_clipStart is not { } clipStart)
        {
            return null;
        }

        var segments = new List<HlsSegment>();
        var duration = TimeSpan.Zero;
        var capped = false;
        foreach (var (segment, start) in _held)
        {
            if (start < clipStart)
            {
                continue;
            }

            if (until is { } last && start > last)
            {
                break;
            }

            if (duration + segment.Duration > MaxDuration)
            {
                capped = true;
                break;
            }

            segments.Add(segment);
            duration += segment.Duration;
        }

        return segments.Count == 0 ? null : new ClipSegments(segments, clipStart, capped);
    }

    private void Trim()
    {
        if (_recording && _clipStart is { } clipStart)
        {
            // Während der Aufnahme zählt nur der Clip; was davor liegt, braucht niemand mehr.
            _held.RemoveAll(e => e.Start < clipStart);
            return;
        }

        var keepFrom = _analyzed - PreRoll;
        while (_held.Count > 1 && _held[0].Start + _held[0].Segment.Duration <= keepFrom)
        {
            _held.RemoveAt(0);
        }

        // Obergrenze für den Speicher, falls die Analyse hängt: nie mehr als die Höchstdauer plus ein Segment.
        while (_held.Count > 1 && _end - _held[1].Start >= MaxDuration)
        {
            _held.RemoveAt(0);
        }
    }
}
