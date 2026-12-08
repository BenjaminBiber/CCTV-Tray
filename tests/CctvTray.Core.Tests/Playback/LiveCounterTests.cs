using CctvTray.Core.Playback;

namespace CctvTray.Core.Tests.Playback;

public sealed class LiveCounterTests
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();

    [Fact]
    public void Initially_NoneLive()
    {
        Assert.Equal("CCTV Tray – 4 Kameras (0 live)", new LiveCounter().ToolTip(4));
    }

    [Fact]
    public void CountsLiveTiles_AndDropsOnOtherStates()
    {
        var counter = new LiveCounter();
        Assert.True(counter.Update(A, "live"));
        Assert.False(counter.Update(A, "live"));
        Assert.True(counter.Update(B, "live"));
        Assert.Equal("CCTV Tray – 2 Kameras (2 live)", counter.ToolTip(2));
        Assert.True(counter.Update(A, "nosignal"));
        Assert.False(counter.Update(A, "connecting"));
        Assert.Equal(1, counter.LiveCount);
    }

    [Fact]
    public void Retain_ForgetsRemovedCameras()
    {
        var counter = new LiveCounter();
        counter.Update(A, "live");
        counter.Update(B, "live");
        counter.Retain([B]);
        Assert.Equal(1, counter.LiveCount);
        counter.Clear();
        Assert.Equal(0, counter.LiveCount);
    }
}
