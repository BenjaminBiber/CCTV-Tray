using CctvTray.Core.Motion;
using CctvTray.Core.Settings;

namespace CctvTray.Core.Tests.Motion;

public class ZoneGeometryTests
{
    private const double W = 640;
    private const double H = 360;

    [Fact]
    public void PixelsAndRelative_RoundTrip()
    {
        var zone = new IgnoreZone { X = 0.25, Y = 0.5, Width = 0.5, Height = 0.25 };

        var rect = ZoneGeometry.ToPixels(zone, W, H);

        Assert.Equal(new ZoneRect(160, 180, 320, 90), rect);
        Assert.Equal(zone, ZoneGeometry.ToRelative(rect, W, H));
    }

    [Fact]
    public void ToRelative_ClampsAndRounds()
    {
        var zone = ZoneGeometry.ToRelative(new ZoneRect(-50, 100, 1000, 1), W, H);

        Assert.Equal(0, zone.X);
        Assert.Equal(1, zone.Width);
        Assert.Equal(Math.Round(100 / H, 4), zone.Y);
        Assert.Equal(Math.Round(1 / H, 4), zone.Height);
        Assert.True(zone.X + zone.Width <= 1);
    }

    [Fact]
    public void ToPixels_ClampsOutOfRangeZone()
    {
        var rect = ZoneGeometry.ToPixels(new IgnoreZone { X = 0.9, Y = -0.1, Width = 0.5, Height = 0.3 }, W, H);

        Assert.Equal(new ZoneRect(576, 0, 64, 72), rect);
    }

    [Fact]
    public void FromDrag_NormalizesDirectionAndClamps()
    {
        Assert.Equal(new ZoneRect(10, 20, 90, 80), ZoneGeometry.FromDrag(100, 100, 10, 20, W, H));
        Assert.Equal(new ZoneRect(600, 0, 40, 50), ZoneGeometry.FromDrag(600, 50, 700, -20, W, H));
    }

    [Fact]
    public void IsLargeEnough_UsesMinRelativeSize()
    {
        Assert.False(ZoneGeometry.IsLargeEnough(new ZoneRect(0, 0, 12, 100), W, H));
        Assert.True(ZoneGeometry.IsLargeEnough(new ZoneRect(0, 0, 12.8, 7.2), W, H));
        Assert.False(ZoneGeometry.IsLargeEnough(new ZoneRect(0, 0, 100, 7), W, H));
    }

    [Fact]
    public void Move_KeepsSizeAndStaysInImage()
    {
        var rect = new ZoneRect(100, 100, 200, 100);

        Assert.Equal(new ZoneRect(150, 80, 200, 100), ZoneGeometry.Move(rect, 50, -20, W, H));
        Assert.Equal(new ZoneRect(440, 0, 200, 100), ZoneGeometry.Move(rect, 1000, -1000, W, H));
        Assert.Equal(new ZoneRect(0, 260, 200, 100), ZoneGeometry.Move(rect, -1000, 1000, W, H));
    }

    [Fact]
    public void Resize_MovesCornerAndKeepsOpposite()
    {
        var rect = new ZoneRect(100, 100, 200, 100);

        Assert.Equal(new ZoneRect(100, 100, 300, 150), ZoneGeometry.Resize(rect, ZoneHandle.BottomRight, 400, 250, W, H));
        Assert.Equal(new ZoneRect(50, 40, 250, 160), ZoneGeometry.Resize(rect, ZoneHandle.TopLeft, 50, 40, W, H));
        Assert.Equal(new ZoneRect(100, 0, 540, 200), ZoneGeometry.Resize(rect, ZoneHandle.TopRight, 900, -50, W, H));
        Assert.Equal(new ZoneRect(0, 100, 300, 260), ZoneGeometry.Resize(rect, ZoneHandle.BottomLeft, -10, 999, W, H));
        Assert.Equal(rect, ZoneGeometry.Resize(rect, ZoneHandle.Move, 0, 0, W, H));
    }

    [Fact]
    public void Resize_EnforcesMinimumSizeWhenCrossing()
    {
        var rect = new ZoneRect(100, 100, 200, 100);

        var result = ZoneGeometry.Resize(rect, ZoneHandle.BottomRight, 0, 0, W, H);

        Assert.Equal(100, result.X);
        Assert.Equal(100, result.Y);
        Assert.Equal(W * ZoneGeometry.MinRelativeSize, result.Width, 6);
        Assert.Equal(H * ZoneGeometry.MinRelativeSize, result.Height, 6);
    }

    [Fact]
    public void HitTest_FindsCornersBodyAndTopmost()
    {
        IReadOnlyList<ZoneRect> zones = [new(100, 100, 200, 100), new(250, 150, 100, 100)];

        Assert.Equal(new ZoneHit(0, ZoneHandle.TopLeft), ZoneGeometry.HitTest(zones, 103, 98, 5));
        Assert.Equal(new ZoneHit(0, ZoneHandle.TopRight), ZoneGeometry.HitTest(zones, 300, 100, 5));
        Assert.Equal(new ZoneHit(0, ZoneHandle.BottomLeft), ZoneGeometry.HitTest(zones, 100, 200, 5));
        Assert.Equal(new ZoneHit(1, ZoneHandle.BottomRight), ZoneGeometry.HitTest(zones, 352, 248, 5));
        Assert.Equal(new ZoneHit(0, ZoneHandle.Move), ZoneGeometry.HitTest(zones, 150, 150, 5));
        Assert.Equal(new ZoneHit(1, ZoneHandle.Move), ZoneGeometry.HitTest(zones, 280, 180, 5));
        Assert.Null(ZoneGeometry.HitTest(zones, 10, 10, 5));
    }
}
