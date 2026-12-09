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
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SlowTinyObject_DetectedAtHighSensitivity(int seed)
    {
        // 14×7 = 98 px ≈ 0,17 %, 2 px je Bild
        var snow = new SnowFactory(seed);

        var starts = Starts(new MotionDetector(10), i => snow.Next(
            i < ObjectFrom ? null : (40 + (2 * (i - ObjectFrom)), 120, 14, 7), snow: false));

        Assert.True(starts >= 1);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SlowSmallObject_DetectedAtHighSensitivityInSnow(int seed)
    {
        // 26×14 = 364 px ≈ 0,63 %, 2 px je Bild – über der Mindestfläche bei Niederschlag (0,5 %, CCTV-F0006 O2)
        var snow = new SnowFactory(seed);

        var starts = Starts(new MotionDetector(10), i => snow.Next(
            i < ObjectFrom ? null : (40 + (2 * (i - ObjectFrom)), 120, 26, 14)));

        Assert.True(starts >= 1);
    }

    [Fact]
    public void Precipitation_RaisesMinAreaOnlyWhileSnowing()
    {
        // Schnee bis Bild 40, danach ein 0,17-%-Objekt ohne Schnee: nach Ablauf der Haltezeit wieder erkannt.
        var snow = new SnowFactory(1);
        var detector = new MotionDetector(10);
        var startedAt = -1;
        for (var i = 0; i < Frames && startedAt < 0; i++)
        {
            var frame = snow.Next(i < 40 ? null : (40 + (2 * (i - 40)), 120, 14, 7), snow: i < 40);
            if (detector.Process(frame, FrameFactory.At(i)).Transition == MotionTransition.MotionStarted)
            {
                startedAt = i;
            }
        }

        Assert.True(startedAt >= 40, $"Start bei Bild {startedAt}");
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
