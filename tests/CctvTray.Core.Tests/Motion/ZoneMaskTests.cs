using CctvTray.Core.Motion;
using CctvTray.Core.Settings;

namespace CctvTray.Core.Tests.Motion;

public class ZoneMaskTests
{
    private const int W = MotionDetector.FrameWidth;
    private const int H = MotionDetector.FrameHeight;

    private static IgnoreZone Zone(double x, double y, double w, double h) => new() { X = x, Y = y, Width = w, Height = h };

    [Fact]
    public void NoZones_IgnoresNothing()
    {
        Assert.Equal(0, new ZoneMask(null).IgnoredCount);
        Assert.Equal(0, new ZoneMask([]).IgnoredCount);
    }

    [Fact]
    public void FullImage_IgnoresEverything()
    {
        var mask = new ZoneMask([Zone(0, 0, 1, 1)]);

        Assert.Equal(MotionDetector.FrameSize, mask.IgnoredCount);
        Assert.True(mask.IsIgnored(0, 0));
        Assert.True(mask.IsIgnored(159, 89));
    }

    [Fact]
    public void ZeroSize_IgnoresNothing()
    {
        Assert.Equal(0, new ZoneMask([Zone(0.5, 0.5, 0, 0), Zone(1, 1, 0, 0)]).IgnoredCount);
    }

    [Fact]
    public void EdgesAreRoundedToGrid()
    {
        // x = 0,6 px → 1, Ende 10,6 px → 11; y = 1,4 px → 1, Ende 3,6 px → 4
        var mask = new ZoneMask([Zone(0.6 / W, (1 + 0.4) / H, 10.0 / W, 2.2 / H)]);

        Assert.False(mask.IsIgnored(0, 2));
        Assert.True(mask.IsIgnored(1, 1));
        Assert.True(mask.IsIgnored(10, 3));
        Assert.False(mask.IsIgnored(11, 2));
        Assert.False(mask.IsIgnored(5, 0));
        Assert.False(mask.IsIgnored(5, 4));
        Assert.Equal(10 * 3, mask.IgnoredCount);
    }

    [Fact]
    public void OverlappingZones_CountOnce()
    {
        var mask = new ZoneMask([Zone(0, 0, 10.0 / W, 10.0 / H), Zone(5.0 / W, 5.0 / H, 10.0 / W, 10.0 / H)]);

        Assert.Equal(100 + 100 - 25, mask.IgnoredCount);
    }

    [Fact]
    public void ValuesOutsideRange_AreClamped()
    {
        var mask = new ZoneMask([Zone(-0.5, 0.5, 2, 1)]);

        Assert.Equal(W * (H / 2), mask.IgnoredCount);
        Assert.False(mask.IsIgnored(0, (H / 2) - 1));
        Assert.True(mask.IsIgnored(0, H / 2));
    }
}
