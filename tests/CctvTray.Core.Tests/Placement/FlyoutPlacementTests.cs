using CctvTray.Core.Placement;

namespace CctvTray.Core.Tests.Placement;

public sealed class FlyoutPlacementTests
{
    private static readonly PixelRect Monitor = new(0, 0, 1920, 1080);

    private static PlacementResult Compute(
        PixelRect work, PixelRect? icon, double dpi = 1.0, double widthDip = 640,
        PixelRect? monitor = null, PixelRect? taskbar = null) =>
        FlyoutPlacement.Compute(new PlacementInput(icon, monitor ?? Monitor, work, taskbar, dpi, widthDip));

    [Fact]
    public void TaskbarBottom_TrayRight_AnchorsBottomRight()
    {
        var result = Compute(new PixelRect(0, 0, 1920, 1040), new PixelRect(1800, 1045, 1824, 1069));
        Assert.Equal(Corner.BottomRight, result.Corner);
        Assert.Equal(new PixelRect(1272, 672, 1912, 1032), result.Rect);
    }

    [Fact]
    public void TaskbarBottom_TrayLeft_AnchorsBottomLeft()
    {
        var result = Compute(new PixelRect(0, 0, 1920, 1040), new PixelRect(20, 1045, 44, 1069));
        Assert.Equal(Corner.BottomLeft, result.Corner);
        Assert.Equal(8, result.Rect.Left);
    }

    [Fact]
    public void TaskbarTop_Dpi15_AnchorsTopRightBelowTaskbar()
    {
        var result = Compute(new PixelRect(0, 60, 1920, 1080), new PixelRect(1800, 10, 1836, 46), dpi: 1.5);
        Assert.Equal(Corner.TopRight, result.Corner);
        // 640 DIP × 1.5 = 960 × 540 px, Abstand 8 DIP × 1.5 = 12 px.
        Assert.Equal(new PixelRect(948, 72, 1908, 612), result.Rect);
    }

    [Fact]
    public void TaskbarLeft_TrayBottom_AnchorsBottomLeft()
    {
        var result = Compute(new PixelRect(60, 0, 1920, 1080), new PixelRect(10, 1000, 50, 1030));
        Assert.Equal(Corner.BottomLeft, result.Corner);
        Assert.Equal(new PixelRect(68, 712, 708, 1072), result.Rect);
    }

    [Fact]
    public void TaskbarRight_TrayBottom_AnchorsBottomRight()
    {
        var result = Compute(new PixelRect(0, 0, 1860, 1080), new PixelRect(1870, 1000, 1910, 1030));
        Assert.Equal(Corner.BottomRight, result.Corner);
        Assert.Equal(1852, result.Rect.Right);
    }

    [Fact]
    public void TaskbarRight_TrayTop_AnchorsTopRight()
    {
        var result = Compute(new PixelRect(0, 0, 1860, 1080), new PixelRect(1870, 20, 1910, 50));
        Assert.Equal(Corner.TopRight, result.Corner);
        Assert.Equal(8, result.Rect.Top);
    }

    [Fact]
    public void AutoHideBottom_KeepsTaskbarThicknessFree()
    {
        var result = Compute(Monitor, new PixelRect(1800, 1045, 1824, 1069), taskbar: new PixelRect(0, 1032, 1920, 1080));
        Assert.Equal(Corner.BottomRight, result.Corner);
        Assert.Equal(1032 - 8, result.Rect.Bottom);
    }

    [Fact]
    public void AutoHideTop_AnchorsTopBelowTaskbar()
    {
        var result = Compute(Monitor, new PixelRect(1800, 5, 1824, 29), taskbar: new PixelRect(0, 0, 1920, 48));
        Assert.Equal(Corner.TopRight, result.Corner);
        Assert.Equal(48 + 8, result.Rect.Top);
    }

    [Fact]
    public void SecondMonitorWithNegativeCoordinates()
    {
        var monitor = new PixelRect(-1920, -200, 0, 880);
        var work = new PixelRect(-1920, -200, 0, 840);
        var result = Compute(work, new PixelRect(-100, 845, -76, 869), monitor: monitor);
        Assert.Equal(Corner.BottomRight, result.Corner);
        Assert.Equal(new PixelRect(-648, 472, -8, 832), result.Rect);
    }

    [Theory]
    [InlineData(1.0, 640, 360, 8)]
    [InlineData(1.5, 960, 540, 12)]
    [InlineData(2.0, 1280, 720, 16)]
    public void ScalesSizeAndMarginWithDpi(double dpi, int width, int height, int margin)
    {
        var monitor = new PixelRect(0, 0, 3840, 2160);
        var work = new PixelRect(0, 0, 3840, 2100);
        var result = Compute(work, new PixelRect(3700, 2110, 3740, 2150), dpi, monitor: monitor);
        Assert.Equal(width, result.Rect.Width);
        Assert.Equal(height, result.Rect.Height);
        Assert.Equal(3840 - margin, result.Rect.Right);
        Assert.Equal(2100 - margin, result.Rect.Bottom);
    }

    [Fact]
    public void LimitsToEightyPercentOfWorkArea()
    {
        var result = Compute(new PixelRect(0, 0, 1920, 1040), null, widthDip: 5000);
        // Höhe begrenzt: 1040 × 16/9 × 0.8 ≈ 1479 px breit.
        Assert.True(result.Rect.Width <= 1920 * 0.8);
        Assert.True(result.Rect.Height <= 1040 * 0.8);
        Assert.Equal(1479, result.Rect.Width);
    }

    [Fact]
    public void EnforcesMinimumWidth()
    {
        var result = Compute(new PixelRect(0, 0, 1920, 1040), null, widthDip: 100);
        Assert.Equal(320, result.Rect.Width);
        Assert.Equal(180, result.Rect.Height);
    }

    [Fact]
    public void KeepsSixteenByNine()
    {
        var result = Compute(new PixelRect(0, 0, 1920, 1040), null, dpi: 1.25, widthDip: 700);
        Assert.Equal(875, result.Rect.Width);
        Assert.Equal(492, result.Rect.Height);
    }

    [Fact]
    public void NullIconRect_FallsBackToTrayOnRight()
    {
        var bottom = Compute(new PixelRect(0, 0, 1920, 1040), null);
        Assert.Equal(Corner.BottomRight, bottom.Corner);
        var top = Compute(new PixelRect(0, 48, 1920, 1080), null);
        Assert.Equal(Corner.TopRight, top.Corner);
    }
}
