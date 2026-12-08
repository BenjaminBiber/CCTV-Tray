using CctvTray.Core.Playback;

namespace CctvTray.Core.Tests.Playback;

public class ProxyWhitelistTests
{
    private static readonly Uri Cam1 = new("https://hofkamera.weidezaun.net/hls/cam1/index.m3u8");
    private static readonly Uri Cam2 = new("http://192.168.1.20:8888/live/cam/index.m3u8");

    [Fact]
    public void EmptyWhitelistAllowsNothing()
    {
        Assert.False(new ProxyWhitelist().IsAllowed(Cam1));
    }

    [Fact]
    public void ResetAllowsCameraHostsWithAnyPath()
    {
        var whitelist = new ProxyWhitelist();

        whitelist.Reset([Cam1, Cam2]);

        Assert.True(whitelist.IsAllowed(Cam1));
        Assert.True(whitelist.IsAllowed(new Uri("https://hofkamera.weidezaun.net/other/path.ts?x=1")));
        Assert.True(whitelist.IsAllowed(Cam2));
    }

    [Fact]
    public void HostComparisonIsCaseInsensitive()
    {
        var whitelist = new ProxyWhitelist();

        whitelist.Reset([Cam1]);

        Assert.True(whitelist.IsAllowed(new Uri("https://HOFKAMERA.weidezaun.net/a.ts")));
    }

    [Fact]
    public void PortIsPartOfTheHost()
    {
        var whitelist = new ProxyWhitelist();
        whitelist.Reset([Cam2]);

        Assert.False(whitelist.IsAllowed(new Uri("http://192.168.1.20:9999/live/cam/index.m3u8")));
        Assert.False(whitelist.IsAllowed(new Uri("http://192.168.1.20/live/cam/index.m3u8")));
    }

    [Fact]
    public void UnknownHostIsRejected()
    {
        var whitelist = new ProxyWhitelist();
        whitelist.Reset([Cam1]);

        Assert.False(whitelist.IsAllowed(new Uri("https://evil.example/a.ts")));
    }

    [Fact]
    public void AddHostAllowsRedirectTarget()
    {
        var whitelist = new ProxyWhitelist();
        whitelist.Reset([Cam1]);

        whitelist.AddHost("CDN.Example.net:8443");

        Assert.True(whitelist.IsAllowed(new Uri("https://cdn.example.net:8443/seg1.ts")));
    }

    [Fact]
    public void ResetDropsAddedHostsAndOldCameras()
    {
        var whitelist = new ProxyWhitelist();
        whitelist.Reset([Cam1]);
        whitelist.AddHost("cdn.example.net");

        whitelist.Reset([Cam2]);

        Assert.False(whitelist.IsAllowed(Cam1));
        Assert.False(whitelist.IsAllowed(new Uri("https://cdn.example.net/seg1.ts")));
        Assert.True(whitelist.IsAllowed(Cam2));
    }

    [Fact]
    public void TemporaryAllowanceEndsOnDispose()
    {
        var whitelist = new ProxyWhitelist();

        var lease = whitelist.AllowTemporarily(Cam1);
        Assert.True(whitelist.IsAllowed(Cam1));

        lease.Dispose();
        Assert.False(whitelist.IsAllowed(Cam1));
    }

    [Fact]
    public void TemporaryAllowanceSurvivesReset()
    {
        var whitelist = new ProxyWhitelist();
        using var lease = whitelist.AllowTemporarily(Cam1);

        whitelist.Reset([Cam2]);

        Assert.True(whitelist.IsAllowed(Cam1));
    }

    [Fact]
    public void OverlappingTemporaryAllowancesLastUntilTheLastIsDisposed()
    {
        var whitelist = new ProxyWhitelist();
        var first = whitelist.AllowTemporarily(Cam1);
        var second = whitelist.AllowTemporarily(Cam1);

        first.Dispose();
        first.Dispose();
        Assert.True(whitelist.IsAllowed(Cam1));

        second.Dispose();
        Assert.False(whitelist.IsAllowed(Cam1));
    }

    [Fact]
    public void TemporaryAllowanceDoesNotRemoveCameraHost()
    {
        var whitelist = new ProxyWhitelist();
        whitelist.Reset([Cam1]);

        whitelist.AllowTemporarily(Cam1).Dispose();

        Assert.True(whitelist.IsAllowed(Cam1));
    }

    [Fact]
    public async Task ConcurrentAccessIsSafe()
    {
        var whitelist = new ProxyWhitelist();
        whitelist.Reset([Cam1]);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() =>
        {
            for (var n = 0; n < 500; n++)
            {
                whitelist.AddHost($"h{i}-{n}.example");
                using var lease = whitelist.AllowTemporarily(Cam2);
                Assert.True(whitelist.IsAllowed(Cam1));
                Assert.True(whitelist.IsAllowed(Cam2));
            }
        })));

        Assert.False(whitelist.IsAllowed(Cam2));
    }
}
