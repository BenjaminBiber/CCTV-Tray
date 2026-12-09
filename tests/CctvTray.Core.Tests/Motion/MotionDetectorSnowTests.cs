using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

/// <summary>Schneefilter über zeitliche Überlappung (specs/003 plan.md › MotionDetector), je drei feste Seeds.</summary>
public class MotionDetectorSnowTests
{
    private const int Frames = 120;
    private const int ObjectFrom = 10;

    private static int Starts(MotionDetector detector, Func<int, byte[]> frame)
    {
        var starts = 0;
        for (var i = 0; i < Frames; i++)
        {
            if (detector.Process(frame(i), FrameFactory.At(i)).Transition == MotionTransition.MotionStarted)
            {
                starts++;
            }
        }

        return starts;
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 5)]
    [InlineData(3, 5)]
    [InlineData(1, 10)]
    [InlineData(2, 10)]
    [InlineData(3, 10)]
    public void HeavySnow_ReportsNothing(int seed, int sensitivity)
    {
        var snow = new SnowFactory(seed);

        Assert.Equal(0, Starts(new MotionDetector(sensitivity), _ => snow.Next()));
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 5)]
    [InlineData(3, 5)]
    [InlineData(1, 10)]
    [InlineData(2, 10)]
    [InlineData(3, 10)]
    public void HeavySnowAtNight_ReportsNothing(int seed, int sensitivity)
    {
        var snow = new SnowFactory(seed, night: true);

        Assert.Equal(0, Starts(new MotionDetector(sensitivity), _ => snow.Next()));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void SlowTinyObject_DetectedAtHighSensitivity(int seed, bool withSnow)
    {
        // 14×7 = 98 px ≈ 0,17 %, 2 px je Bild
        var snow = new SnowFactory(seed);

        var starts = Starts(new MotionDetector(10), i => snow.Next(
            i < ObjectFrom ? null : (40 + (2 * (i - ObjectFrom)), 120, 14, 7), snow: withSnow));

        Assert.True(starts >= 1);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void OnePercentObject_DetectedWithSnow(int seed)
    {
        // 32×18 = 576 px = 1 %, 8 px je Bild
        var snow = new SnowFactory(seed);

        var starts = Starts(new MotionDetector(5), i => snow.Next(
            i < ObjectFrom ? null : (10 + (8 * (i - ObjectFrom) % 270), 80, 32, 18)));

        Assert.True(starts >= 1);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void TwoPercentFastObject_DetectedWithSnow(int seed)
    {
        // 48×24 = 1152 px = 2 %, 25 px je Bild
        var snow = new SnowFactory(seed);

        var starts = Starts(new MotionDetector(5), i => snow.Next(
            i < ObjectFrom ? null : (25 * (i - ObjectFrom) % 272, 70, 48, 24)));

        Assert.True(starts >= 1);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void LargeObjectCrossingInTwoFrames_DetectedByLargeAreaException(int seed)
    {
        // 64×36 = 2304 px = 4 %, durchquert das Bild in 2 Bildern (Bild 20 und 21)
        var snow = new SnowFactory(seed);

        var starts = Starts(new MotionDetector(5), i => snow.Next(
            i is 20 or 21 ? (10 + (160 * (i - 20)), 60, 64, 36) : null));

        Assert.Equal(1, starts);
    }
}
