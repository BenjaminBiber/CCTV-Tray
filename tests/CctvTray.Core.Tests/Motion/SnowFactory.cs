using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

/// <summary>
/// Erzeugt Analyse-Frames mit starkem Schneefall (fester Seed): 300 kleine Flocken (Radius 1–3 px, 30–60 px Fallweg
/// je Bild) und 2–4 große Flocken (Radius 6–10 px), die das Bild in 1–2 Bildern durchqueren. Optional ein helles
/// Rechteck als bewegtes Objekt.
/// </summary>
internal sealed class SnowFactory
{
    private const int SmallFlakes = 300;
    private const int MaxLargeFlakes = 4;

    private readonly Random _random;
    private readonly FrameFactory _noise;
    private readonly int _level;
    private readonly int _flakeLevel;
    private readonly Flake[] _small = new Flake[SmallFlakes];
    private readonly Flake[] _large = new Flake[MaxLargeFlakes];
    private readonly int _largeCount;

    /// <summary>Erzeugt die Szene.</summary>
    /// <param name="seed">Seed für Flocken und Rauschen.</param>
    /// <param name="night">Nacht-IR: dunkler Hintergrund, sehr helle Flocken.</param>
    public SnowFactory(int seed, bool night = false)
    {
        _random = new Random(seed);
        _noise = new FrameFactory(seed, night ? 4 : 12);
        _level = night ? 25 : 120;
        _flakeLevel = night ? 250 : 235;
        for (var i = 0; i < SmallFlakes; i++)
        {
            _small[i] = NewSmall(_random.NextDouble() * MotionDetector.FrameHeight);
        }

        _largeCount = _random.Next(2, MaxLargeFlakes + 1);
        for (var i = 0; i < _largeCount; i++)
        {
            _large[i] = NewLarge(-_random.Next(0, 400));
        }
    }

    /// <summary>Hintergrundhelligkeit.</summary>
    public int Level => _level;

    /// <summary>Nächstes Bild; ohne <paramref name="snow"/> nur Grund und Objekt.</summary>
    /// <param name="rect">Helles Objekt (Pixel), <c>null</c> = keins.</param>
    /// <param name="rectLevel">Helligkeit des Objekts.</param>
    /// <param name="snow">Schnee zeichnen und weiterbewegen.</param>
    public byte[] Next((int X, int Y, int W, int H)? rect = null, int rectLevel = 220, bool snow = true)
    {
        var frame = _noise.Frame(_level, rect, rectLevel);
        if (!snow)
        {
            return frame;
        }

        for (var i = 0; i < SmallFlakes; i++)
        {
            Draw(frame, _small[i]);
            var f = _small[i];
            _small[i] = f with { Y = f.Y + f.Speed, X = f.X + f.Drift };
            if (_small[i].Y - _small[i].Radius > MotionDetector.FrameHeight)
            {
                _small[i] = NewSmall(-_random.Next(0, 30));
            }
        }

        for (var i = 0; i < _largeCount; i++)
        {
            Draw(frame, _large[i]);
            var f = _large[i];
            _large[i] = f with { Y = f.Y + f.Speed, X = f.X + f.Drift };
            if (_large[i].Y - _large[i].Radius > MotionDetector.FrameHeight)
            {
                _large[i] = NewLarge(-_random.Next(10, 200));
            }
        }

        return frame;
    }

    private Flake NewSmall(double y) => new(
        _random.NextDouble() * MotionDetector.FrameWidth, y, _random.Next(1, 4), _random.Next(30, 61),
        (_random.NextDouble() * 8) - 4);

    private Flake NewLarge(double y) => new(
        _random.NextDouble() * MotionDetector.FrameWidth, y, _random.Next(6, 11), _random.Next(100, 200),
        (_random.NextDouble() * 30) - 15);

    private void Draw(byte[] frame, Flake f)
    {
        var r = f.Radius;
        for (var dy = -r; dy <= r; dy++)
        {
            var y = (int)Math.Round(f.Y) + dy;
            if (y < 0 || y >= MotionDetector.FrameHeight)
            {
                continue;
            }

            for (var dx = -r; dx <= r; dx++)
            {
                var x = (int)Math.Round(f.X) + dx;
                if (x < 0 || x >= MotionDetector.FrameWidth || (dx * dx) + (dy * dy) > r * r)
                {
                    continue;
                }

                frame[(y * MotionDetector.FrameWidth) + x] = (byte)_flakeLevel;
            }
        }
    }

    private readonly record struct Flake(double X, double Y, int Radius, int Speed, double Drift);
}
