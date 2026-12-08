using CctvTray.Core.Discovery;
using CctvTray.Core.Settings;

namespace CctvTray.Core.Tests.Discovery;

public class NameSuggesterTests
{
    [Theory]
    [InlineData("https://hofkamera.example/hls/cam1/index.m3u8", "Cam1")]
    [InlineData("https://hofkamera.example/hls/cam4/index.m3u8?session=x", "Cam4")]
    [InlineData("https://h.example/streams/stall-nord/playlist.m3u8", "Stall-nord")]
    [InlineData("https://h.example/Garten%20Ost/master.m3u8", "Garten Ost")]
    public void FromPath_UsesSegmentBeforeFile(string url, string expected)
    {
        Assert.Equal(expected, NameSuggester.FromPath(new Uri(url)));
    }

    [Theory]
    [InlineData("https://h.example/hls/index.m3u8")]
    [InlineData("https://h.example/live/index.m3u8")]
    [InlineData("https://h.example/stream/index.m3u8")]
    [InlineData("https://h.example/Live/master.m3u8")]
    [InlineData("https://h.example/video/7/index.m3u8")]
    [InlineData("https://h.example/index.m3u8")]
    public void FromPath_GenericOrMissingSegment_ReturnsNull(string url)
    {
        Assert.Null(NameSuggester.FromPath(new Uri(url)));
    }

    [Fact]
    public void SuggestAll_GenericSegments_UsePageTitleWithRunningNumber()
    {
        var names = NameSuggester.SuggestAll(
            [
                new Uri("https://h.example/live/a/index.m3u8"),
                new Uri("https://h.example/hls/index.m3u8"),
                new Uri("https://h.example/hls/cam2/index.m3u8"),
                new Uri("https://h.example/stream/index.m3u8"),
            ],
            "  Hofkamera  ");

        Assert.Equal(["A", "Hofkamera 1", "Cam2", "Hofkamera 2"], names);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void SuggestAll_WithoutTitle_FallsBackToKamera(string? title)
    {
        var names = NameSuggester.SuggestAll([new Uri("https://h.example/live/index.m3u8")], title);

        Assert.Equal(["Kamera 1"], names);
    }

    [Fact]
    public void SuggestAll_LongTitle_IsShortenedToValidName()
    {
        var title = new string('x', 60);

        var name = Assert.Single(NameSuggester.SuggestAll([new Uri("https://h.example/hls/index.m3u8")], title));

        Assert.Equal(CameraList.MaxNameLength, name.Length);
        Assert.EndsWith(" 1", name, StringComparison.Ordinal);
        Assert.Empty(CameraList.ValidateEntry(name, "https://h.example/hls/index.m3u8", []));
    }

    [Fact]
    public void SuggestAll_LongSegment_IsShortenedToValidName()
    {
        var segment = new string('k', 55);

        var name = Assert.Single(NameSuggester.SuggestAll([new Uri($"https://h.example/{segment}/index.m3u8")], null));

        Assert.Equal(CameraList.MaxNameLength, name.Length);
        Assert.StartsWith("K", name, StringComparison.Ordinal);
    }

    [Fact]
    public void SuggestAll_TitleWithLineBreaks_IsCollapsed()
    {
        var name = Assert.Single(NameSuggester.SuggestAll([new Uri("https://h.example/hls/index.m3u8")], "Live\n  Kameras\t·  Hof"));

        Assert.Equal("Live Kameras · Hof 1", name);
    }
}
