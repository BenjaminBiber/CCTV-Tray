using CctvTray.Core.Playback;

namespace CctvTray.Core.Tests.Playback;

public class ProxyUrlTests
{
    // Dieselben Fälle stehen in src/CctvTray.App/Web/tests/proxy-url.test.mjs.
    public static TheoryData<string, string> Cases => new()
    {
        { "https://hofkamera.weidezaun.net/hls/cam1/index.m3u8", "https://proxy.cctv.invalid/https/hofkamera.weidezaun.net/hls/cam1/index.m3u8" },
        { "https://hofkamera.weidezaun.net/hls/cam1/video1_stream.m3u8?session=abc", "https://proxy.cctv.invalid/https/hofkamera.weidezaun.net/hls/cam1/video1_stream.m3u8?session=abc" },
        { "http://192.168.1.20:8888/live/cam/index.m3u8", "https://proxy.cctv.invalid/http/192.168.1.20:8888/live/cam/index.m3u8" },
        { "http://[::1]:8080/a.m3u8", "https://proxy.cctv.invalid/http/[::1]:8080/a.m3u8" },
        { "https://example.com/my%20cam/index.m3u8", "https://proxy.cctv.invalid/https/example.com/my%20cam/index.m3u8" },
        { "https://example.com/a/b.m3u8?session=abc&x=1", "https://proxy.cctv.invalid/https/example.com/a/b.m3u8?session=abc&x=1" },
        { "https://Example.COM/Stream.m3u8", "https://proxy.cctv.invalid/https/example.com/Stream.m3u8" },
        { "https://example.com:8443/a.m3u8", "https://proxy.cctv.invalid/https/example.com:8443/a.m3u8" },
        { "https://example.com", "https://proxy.cctv.invalid/https/example.com/" },
    };

    public static TheoryData<string> InvalidProxyUrls => new()
    {
        "https://proxy.cctv.invalid/ftp/x",
        "https://proxy.cctv.invalid/",
        "https://proxy.cctv.invalid/https",
        "https://proxy.cctv.invalid/https/",
        "https://proxy.cctv.invalid//example.com/a",
        "https://proxy.cctv.invalid/https/user@example.com/a",
        "http://proxy.cctv.invalid/https/example.com/a",
        "https://app.cctv.invalid/https/example.com/a",
        "https://example.com/https/example.com/a",
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void ToProxyMapsOriginalToProxyAddress(string original, string expected)
    {
        Assert.Equal(expected, ProxyUrl.ToProxy(new Uri(original)).AbsoluteUri);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void TryParseReturnsOriginal(string original, string proxy)
    {
        Assert.True(ProxyUrl.TryParse(new Uri(proxy), out var parsed));
        Assert.Equal(new Uri(original).AbsoluteUri, parsed!.AbsoluteUri);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ToProxyAndTryParseAreInverse(string original, string _)
    {
        var uri = new Uri(original);

        Assert.True(ProxyUrl.TryParse(ProxyUrl.ToProxy(uri), out var roundTrip));
        Assert.Equal(uri.AbsoluteUri, roundTrip!.AbsoluteUri);
    }

    [Fact]
    public void ToProxyAcceptsIdnAsPunycode()
    {
        var proxy = ProxyUrl.ToProxy(new Uri("https://bücher.example/a.m3u8"));

        Assert.Equal("https://proxy.cctv.invalid/https/xn--bcher-kva.example/a.m3u8", proxy.AbsoluteUri);
    }

    [Fact]
    public void ToProxyDropsFragment()
    {
        var proxy = ProxyUrl.ToProxy(new Uri("https://example.com/a.m3u8#frag"));

        Assert.Equal("https://proxy.cctv.invalid/https/example.com/a.m3u8", proxy.AbsoluteUri);
    }

    [Theory]
    [InlineData("ftp://example.com/a")]
    [InlineData("file:///C:/a.m3u8")]
    public void ToProxyRejectsOtherSchemes(string original)
    {
        Assert.Throws<ArgumentException>(() => ProxyUrl.ToProxy(new Uri(original)));
    }

    [Fact]
    public void ToProxyRejectsRelativeUri()
    {
        Assert.Throws<ArgumentException>(() => ProxyUrl.ToProxy(new Uri("/a.m3u8", UriKind.Relative)));
    }

    [Theory]
    [MemberData(nameof(InvalidProxyUrls))]
    public void TryParseRejectsInvalidProxyUrls(string proxy)
    {
        Assert.False(ProxyUrl.TryParse(new Uri(proxy), out var original));
        Assert.Null(original);
    }

    [Fact]
    public void TryParseRejectsNull()
    {
        Assert.False(ProxyUrl.TryParse(null, out var original));
        Assert.Null(original);
    }

    [Fact]
    public void TryParseAcceptsProxyHostInAnyCase()
    {
        Assert.True(ProxyUrl.TryParse(new Uri("https://PROXY.cctv.invalid/https/example.com/a.m3u8"), out var original));
        Assert.Equal("https://example.com/a.m3u8", original!.AbsoluteUri);
    }
}
