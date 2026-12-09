using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

/// <summary>Erzeugt synthetische Grau-Frames in Analysegröße (MotionDetector.FrameWidth × FrameHeight) mit zeitlichem Rauschen (fester Seed).</summary>
internal sealed class FrameFactory(int seed = 42, double sigma = 12)
{
    private readonly Random _random = new(seed);

    /// <summary>Zeitstempel des Frames <paramref name="index"/> bei 2 fps.</summary>
    public static TimeSpan At(int index) => TimeSpan.FromMilliseconds(index * 500);

    /// <summary>Gleichmäßiges Bild mit Helligkeit <paramref name="level"/>, optional mit hellem Rechteck.</summary>
    public byte[] Frame(int level = 120, (int X, int Y, int W, int H)? rect = null, int rectLevel = 230)
    {
        var frame = new byte[MotionDetector.FrameSize];
        for (var y = 0; y < MotionDetector.FrameHeight; y++)
        {
            for (var x = 0; x < MotionDetector.FrameWidth; x++)
            {
                var inside = rect is { } r && x >= r.X && x < r.X + r.W && y >= r.Y && y < r.Y + r.H;
                var value = (inside ? rectLevel : level) + (Gaussian() * sigma);
                frame[(y * MotionDetector.FrameWidth) + x] = (byte)Math.Clamp(Math.Round(value), 0, 255);
            }
        }

        return frame;
    }

    private double Gaussian()
    {
        // Box-Muller
        var u1 = 1.0 - _random.NextDouble();
        var u2 = _random.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
    }
}
