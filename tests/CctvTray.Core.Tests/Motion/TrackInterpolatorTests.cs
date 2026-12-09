using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

public sealed class TrackInterpolatorTests
{
    private static readonly MotionTrackPoint[] Points =
    [
        new(1000, 0.1, 0.2, 0.1, 0.1),
        new(1200, 0.3, 0.2, 0.1, 0.3),
        new(5000, 0.5, 0.5, 0.2, 0.2),
    ];

    [Fact]
    public void Empty_HasNoBox() => Assert.Null(TrackInterpolator.BoxAt([], TimeSpan.Zero));

    [Fact]
    public void BetweenClosePoints_Interpolates()
    {
        var box = TrackInterpolator.BoxAt(Points, TimeSpan.FromMilliseconds(1100));

        Assert.NotNull(box);
        Assert.Equal(0.2, box.Value.X, 6);
        Assert.Equal(0.2, box.Value.Height, 6);
    }

    [Fact]
    public void ExactPoint_ReturnsIt()
    {
        Assert.Equal(new MotionBox(0.5, 0.5, 0.2, 0.2), TrackInterpolator.BoxAt(Points, TimeSpan.FromMilliseconds(5000)));
    }

    [Fact]
    public void WithinHalfSecond_UsesNearestPoint()
    {
        Assert.Equal(new MotionBox(0.1, 0.2, 0.1, 0.1), TrackInterpolator.BoxAt(Points, TimeSpan.FromMilliseconds(600)));
        Assert.Equal(new MotionBox(0.3, 0.2, 0.1, 0.3), TrackInterpolator.BoxAt(Points, TimeSpan.FromMilliseconds(1700)));
        Assert.Equal(new MotionBox(0.5, 0.5, 0.2, 0.2), TrackInterpolator.BoxAt(Points, TimeSpan.FromMilliseconds(4500)));
    }

    [Fact]
    public void FarFromAnyPoint_HasNoBox()
    {
        Assert.Null(TrackInterpolator.BoxAt(Points, TimeSpan.FromMilliseconds(400)));
        Assert.Null(TrackInterpolator.BoxAt(Points, TimeSpan.FromMilliseconds(3000)));
        Assert.Null(TrackInterpolator.BoxAt(Points, TimeSpan.FromMilliseconds(5600)));
    }
}
