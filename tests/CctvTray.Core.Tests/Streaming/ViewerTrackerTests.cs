using System.Net;
using CctvTray.Core.Streaming;
using Microsoft.Extensions.Time.Testing;

namespace CctvTray.Core.Tests.Streaming;

public class ViewerTrackerTests
{
    private readonly FakeTimeProvider _time = new();

    [Fact]
    public void CountsDistinctAddresses()
    {
        var tracker = new ViewerTracker(_time);

        tracker.Hit(IPAddress.Parse("192.168.1.2"));
        tracker.Hit(IPAddress.Parse("192.168.1.2"));
        tracker.Hit(IPAddress.Parse("192.168.1.3"));
        tracker.Hit(IPAddress.Parse("::ffff:192.168.1.3"));

        Assert.Equal(2, tracker.Count);
    }

    [Fact]
    public void ForgetsAddressesAfter15Seconds()
    {
        var tracker = new ViewerTracker(_time);
        tracker.Hit(IPAddress.Parse("192.168.1.2"));
        _time.Advance(TimeSpan.FromSeconds(10));
        tracker.Hit(IPAddress.Parse("192.168.1.3"));

        _time.Advance(TimeSpan.FromSeconds(4));
        Assert.Equal(2, tracker.Count);

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, tracker.Count);

        _time.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(0, tracker.Count);
    }

    [Fact]
    public void RenewedHitKeepsViewer()
    {
        var tracker = new ViewerTracker(_time);
        tracker.Hit(IPAddress.Parse("10.0.0.5"));
        _time.Advance(TimeSpan.FromSeconds(12));
        tracker.Hit(IPAddress.Parse("10.0.0.5"));
        _time.Advance(TimeSpan.FromSeconds(12));

        Assert.Equal(1, tracker.Count);
        tracker.Reset();
        Assert.Equal(0, tracker.Count);
    }
}
