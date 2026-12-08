using CctvTray.Core.Playback;
using Microsoft.Extensions.Time.Testing;

namespace CctvTray.Core.Tests.Playback;

public sealed class StreamLifecycleTests
{
    private readonly FakeTimeProvider _time = new();
    private int _grace = 60;
    private int _starts;
    private int _stops;

    private StreamLifecycle Create()
    {
        var lifecycle = new StreamLifecycle(_time, () => _grace);
        lifecycle.StartStreams += (_, _) => _starts++;
        lifecycle.StopStreams += (_, _) => _stops++;
        return lifecycle;
    }

    [Fact]
    public void StartsStopped()
    {
        using var lifecycle = Create();
        Assert.Equal(StreamLifecycleState.Stopped, lifecycle.State);
    }

    [Fact]
    public void OpenFromStopped_GoesRunningAndStartsStreams()
    {
        using var lifecycle = Create();
        lifecycle.FlyoutOpened();
        Assert.Equal(StreamLifecycleState.Running, lifecycle.State);
        Assert.Equal(1, _starts);
    }

    [Fact]
    public void OpenTwice_StartsOnlyOnce()
    {
        using var lifecycle = Create();
        lifecycle.FlyoutOpened();
        lifecycle.FlyoutOpened();
        Assert.Equal(1, _starts);
    }

    [Fact]
    public void Close_GoesGraceWithoutStopping()
    {
        using var lifecycle = Create();
        lifecycle.FlyoutOpened();
        lifecycle.FlyoutClosed();
        Assert.Equal(StreamLifecycleState.Grace, lifecycle.State);
        Assert.Equal(0, _stops);
    }

    [Fact]
    public void GraceElapsed_GoesStoppedAndStopsStreams()
    {
        using var lifecycle = Create();
        lifecycle.FlyoutOpened();
        lifecycle.FlyoutClosed();

        _time.Advance(TimeSpan.FromSeconds(59));
        Assert.Equal(StreamLifecycleState.Grace, lifecycle.State);

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(StreamLifecycleState.Stopped, lifecycle.State);
        Assert.Equal(1, _stops);
    }

    [Fact]
    public void OpenDuringGrace_ReturnsToRunningWithoutRestart()
    {
        using var lifecycle = Create();
        lifecycle.FlyoutOpened();
        lifecycle.FlyoutClosed();
        _time.Advance(TimeSpan.FromSeconds(30));

        lifecycle.FlyoutOpened();
        Assert.Equal(StreamLifecycleState.Running, lifecycle.State);
        Assert.Equal(1, _starts);

        _time.Advance(TimeSpan.FromSeconds(120));
        Assert.Equal(StreamLifecycleState.Running, lifecycle.State);
        Assert.Equal(0, _stops);
    }

    [Fact]
    public void ReclosingAfterGraceInterruption_RestartsFullGrace()
    {
        using var lifecycle = Create();
        lifecycle.FlyoutOpened();
        lifecycle.FlyoutClosed();
        _time.Advance(TimeSpan.FromSeconds(50));
        lifecycle.FlyoutOpened();
        lifecycle.FlyoutClosed();

        _time.Advance(TimeSpan.FromSeconds(50));
        Assert.Equal(StreamLifecycleState.Grace, lifecycle.State);
        _time.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(StreamLifecycleState.Stopped, lifecycle.State);
        Assert.Equal(1, _stops);
    }

    [Fact]
    public void GraceZero_GoesDirectlyStopped()
    {
        _grace = 0;
        using var lifecycle = Create();
        lifecycle.FlyoutOpened();
        lifecycle.FlyoutClosed();
        Assert.Equal(StreamLifecycleState.Stopped, lifecycle.State);
        Assert.Equal(1, _stops);
    }

    [Fact]
    public void OpenAfterStopped_StartsAgain()
    {
        using var lifecycle = Create();
        lifecycle.FlyoutOpened();
        lifecycle.FlyoutClosed();
        _time.Advance(TimeSpan.FromSeconds(60));
        lifecycle.FlyoutOpened();
        Assert.Equal(StreamLifecycleState.Running, lifecycle.State);
        Assert.Equal(2, _starts);
    }

    [Fact]
    public void CloseWhileStopped_DoesNothing()
    {
        using var lifecycle = Create();
        lifecycle.FlyoutClosed();
        Assert.Equal(StreamLifecycleState.Stopped, lifecycle.State);
        Assert.Equal(0, _stops);
    }

    [Fact]
    public void GraceSecondsIsReadAtClose()
    {
        using var lifecycle = Create();
        lifecycle.FlyoutOpened();
        _grace = 5;
        lifecycle.FlyoutClosed();
        _time.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(StreamLifecycleState.Stopped, lifecycle.State);
    }
}
