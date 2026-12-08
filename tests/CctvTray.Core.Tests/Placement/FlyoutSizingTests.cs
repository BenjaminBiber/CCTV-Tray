using CctvTray.Core.Placement;

namespace CctvTray.Core.Tests.Placement;

public sealed class FlyoutSizingTests
{
    private static readonly PixelRect Work = new(0, 0, 1920, 1040);
    private static readonly PixelRect Anchor = new(1272, 672, 1912, 1032);

    [Fact]
    public void TopLeft_KeepsBottomRightAndRatio()
    {
        var result = FlyoutSizing.Constrain(new PixelRect(1112, 600, 1912, 1032), Anchor, SizingEdge.TopLeft, 1.0, Work);
        Assert.Equal(1912, result.Right);
        Assert.Equal(1032, result.Bottom);
        Assert.Equal(800, result.Width);
        Assert.InRange(result.Height - result.Width * 9.0 / 16.0, -1, 1);
    }

    [Fact]
    public void Top_DerivesWidthFromHeight()
    {
        var result = FlyoutSizing.Constrain(new PixelRect(1272, 582, 1912, 1032), Anchor, SizingEdge.Top, 1.0, Work);
        Assert.Equal(new PixelRect(1112, 582, 1912, 1032), result);
    }

    [Fact]
    public void Left_IgnoresProposedHeight()
    {
        var result = FlyoutSizing.Constrain(new PixelRect(1012, 672, 1912, 1032), Anchor, SizingEdge.Left, 1.0, Work);
        Assert.Equal(new PixelRect(1012, 526, 1912, 1032), result);
    }

    [Fact]
    public void ClampsToMinimumInDip()
    {
        var result = FlyoutSizing.Resize(Anchor, 100, 1.5, Work);
        Assert.Equal(480, result.Width);
        Assert.Equal(270, result.Height);
    }

    [Fact]
    public void ClampsToEightyPercentOfWorkArea()
    {
        // min(1920, 1040 × 16/9) × 0,8 = 1479,1 px
        var result = FlyoutSizing.Resize(Anchor, 5000, 1.0, Work);
        Assert.Equal(1479, result.Width);
        Assert.Equal(832, result.Height);
        Assert.Equal(1912, result.Right);
    }
}
