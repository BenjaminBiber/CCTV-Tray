using System.Net;
using System.Text.RegularExpressions;
using CctvTray.Core.Streaming;

namespace CctvTray.Core.Tests.Streaming;

public class StreamTokenTests
{
    [Fact]
    public void Create_Returns22CharBase64Url()
    {
        var token = StreamToken.Create();

        Assert.Equal(22, token.Length);
        Assert.Matches(new Regex("^[A-Za-z0-9_-]{22}$"), token);
    }

    [Fact]
    public void Create_TwoTokensDiffer()
    {
        Assert.NotEqual(StreamToken.Create(), StreamToken.Create());
    }

    [Fact]
    public void Matches_ComparesExactly()
    {
        var token = StreamToken.Create();

        Assert.True(StreamToken.Matches(token, token));
        Assert.False(StreamToken.Matches(token, token[..^1]));
        Assert.False(StreamToken.Matches(token, StreamToken.Create()));
        Assert.False(StreamToken.Matches(token, token + "x"));
        Assert.False(StreamToken.Matches(token, null));
        Assert.False(StreamToken.Matches(token, ""));
    }

    [Fact]
    public void UrlBuilder_BuildsPlaylistUrl()
    {
        var url = StreamUrlBuilder.Build(IPAddress.Parse("192.168.1.20"), 47110, "abc_DEF-123");

        Assert.Equal("http://192.168.1.20:47110/live/abc_DEF-123/index.m3u8", url.ToString());
    }

    [Fact]
    public void UrlBuilder_RejectsInvalidPort()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => StreamUrlBuilder.Build(IPAddress.Loopback, 0, "t"));
    }
}
