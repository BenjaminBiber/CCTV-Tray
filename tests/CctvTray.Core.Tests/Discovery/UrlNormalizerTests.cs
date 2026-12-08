using CctvTray.Core.Discovery;

namespace CctvTray.Core.Tests.Discovery;

public class UrlNormalizerTests
{
    [Theory]
    [InlineData("HTTPS://Example.COM/hls/Cam1/index.m3u8", "https://example.com/hls/Cam1/index.m3u8")]
    [InlineData("https://example.com:443/a.m3u8", "https://example.com/a.m3u8")]
    [InlineData("http://example.com:80/a.m3u8", "http://example.com/a.m3u8")]
    [InlineData("https://example.com:8443/a.m3u8", "https://example.com:8443/a.m3u8")]
    [InlineData("https://example.com/a.m3u8?session=abc", "https://example.com/a.m3u8")]
    [InlineData("https://example.com/a.m3u8?cookieCheck=1&token=x", "https://example.com/a.m3u8")]
    [InlineData("https://example.com/a.m3u8?_HLS_msn=5&_HLS_part=1", "https://example.com/a.m3u8")]
    [InlineData("https://example.com/a.m3u8#frag", "https://example.com/a.m3u8")]
    [InlineData("https://example.com/a.m3u8?quality=hd&session=a&b=2", "https://example.com/a.m3u8?quality=hd&b=2")]
    public void Normalize_ProducesExpected(string input, string expected)
    {
        Assert.Equal(expected, UrlNormalizer.Normalize(new Uri(input)));
    }

    [Fact]
    public void Normalize_SameStreamWithDifferentSessions_IsEqual()
    {
        Assert.Equal(
            UrlNormalizer.Normalize(new Uri("https://h.net/hls/cam1/index.m3u8?session=a")),
            UrlNormalizer.Normalize(new Uri("https://h.net/hls/cam1/index.m3u8?session=b")));
    }
}
