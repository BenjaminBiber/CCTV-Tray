using CctvTray.Core.Discovery;

namespace CctvTray.Core.Tests.Discovery;

public class PlaylistClassifierTests
{
    private static readonly string Master = Fixture("master.m3u8");
    private static readonly string Media = Fixture("media.m3u8");

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Discovery", "Fixtures", name));

    private static CapturedPlaylist Captured(string url, string content) => new(new Uri(url), content);

    [Theory]
    [InlineData("https://h.example/hls/cam1/index.m3u8", true)]
    [InlineData("https://h.example/hls/cam1/INDEX.M3U8?session=x", true)]
    [InlineData("http://h.example/a.m3u8", true)]
    [InlineData("https://h.example/hls/cam1/seg1.mp4", false)]
    [InlineData("https://h.example/page?file=a.m3u8", false)]
    [InlineData("blob:https://h.example/0000", false)]
    public void IsPlaylistRequest_ChecksPathExtension(string url, bool expected)
    {
        Assert.Equal(expected, PlaylistClassifier.IsPlaylistRequest(new Uri(url)));
    }

    [Theory]
    [InlineData("application/vnd.apple.mpegurl", true)]
    [InlineData("application/x-mpegURL; charset=utf-8", true)]
    [InlineData("audio/mpegurl", true)]
    [InlineData("text/html", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsPlaylistContentType_KnowsHlsTypes(string? contentType, bool expected)
    {
        Assert.Equal(expected, PlaylistClassifier.IsPlaylistContentType(contentType));
    }

    [Fact]
    public void IsMaster_RecognizesStreamInf()
    {
        Assert.True(PlaylistClassifier.IsMaster(Master));
        Assert.False(PlaylistClassifier.IsMaster(Media));
    }

    [Theory]
    [InlineData("#EXTM3U\n#EXT-X-VERSION:3\n", true)]
    [InlineData("﻿#EXTM3U\n", true)]
    [InlineData("  \r\n#EXTM3U\r\n", true)]
    [InlineData("<html><body>Not found</body></html>", false)]
    [InlineData("", false)]
    public void IsPlaylist_RequiresExtM3uHeader(string content, bool expected)
    {
        Assert.Equal(expected, PlaylistClassifier.IsPlaylist(content));
    }

    [Fact]
    public void Variants_ResolvesRelativeUrisAgainstPlaylist()
    {
        var variants = PlaylistClassifier.Variants(
            new Uri("https://hofkamera.example/hls/cam1/index.m3u8?cookieCheck=1"), Master);

        Assert.Equal([new Uri("https://hofkamera.example/hls/cam1/video1_stream.m3u8")], variants);
    }

    [Fact]
    public void Variants_IncludesAlternativeRenditions()
    {
        const string content = """
            #EXTM3U
            #EXT-X-MEDIA:TYPE=AUDIO,GROUP-ID="aud",NAME="de",URI="audio/de.m3u8"
            #EXT-X-STREAM-INF:BANDWIDTH=800000,AUDIO="aud"
            /abs/low.m3u8
            #EXT-X-STREAM-INF:BANDWIDTH=2000000,AUDIO="aud"
            https://cdn.example/high.m3u8
            """;

        var variants = PlaylistClassifier.Variants(new Uri("https://h.example/live/master.m3u8"), content);

        Assert.Equal(
            [
                new Uri("https://h.example/live/audio/de.m3u8"),
                new Uri("https://h.example/abs/low.m3u8"),
                new Uri("https://cdn.example/high.m3u8"),
            ],
            variants);
    }

    [Fact]
    public void Classify_RemovesVariantsOfMaster()
    {
        var result = PlaylistClassifier.Classify(
        [
            Captured("https://hofkamera.example/hls/cam1/index.m3u8", Master),
            Captured("https://hofkamera.example/hls/cam1/video1_stream.m3u8?session=00000000-0000-0000-0000-000000000000", Media),
        ]);

        var stream = Assert.Single(result);
        Assert.Equal(new Uri("https://hofkamera.example/hls/cam1/index.m3u8"), stream.StreamUrl);
        Assert.True(stream.IsMaster);
    }

    [Fact]
    public void Classify_RemovesVariantsCapturedBeforeTheirMaster()
    {
        var result = PlaylistClassifier.Classify(
        [
            Captured("https://hofkamera.example/hls/cam1/video1_stream.m3u8", Media),
            Captured("https://hofkamera.example/hls/cam1/index.m3u8", Master),
        ]);

        Assert.Equal([new Uri("https://hofkamera.example/hls/cam1/index.m3u8")], result.Select(s => s.StreamUrl));
    }

    [Fact]
    public void Classify_DeduplicatesViaUrlNormalizer()
    {
        var result = PlaylistClassifier.Classify(
        [
            Captured("https://hofkamera.example/hls/cam1/index.m3u8", Master),
            Captured("https://HOFKAMERA.example:443/hls/cam1/index.m3u8?cookieCheck=1", Master),
            Captured("https://hofkamera.example/hls/cam1/index.m3u8?session=abc", Master),
            Captured("https://hofkamera.example/hls/cam2/index.m3u8?cookieCheck=1", Master),
        ]);

        Assert.Equal(
            [
                new Uri("https://hofkamera.example/hls/cam1/index.m3u8"),
                new Uri("https://hofkamera.example/hls/cam2/index.m3u8?cookieCheck=1"),
            ],
            result.Select(s => s.StreamUrl));
    }

    [Fact]
    public void Classify_KeepsStandaloneMediaPlaylist()
    {
        var result = PlaylistClassifier.Classify([Captured("https://other.example/live/garden.m3u8", Media)]);

        var stream = Assert.Single(result);
        Assert.False(stream.IsMaster);
    }

    [Fact]
    public void Classify_DropsResponsesThatAreNoPlaylist()
    {
        var result = PlaylistClassifier.Classify(
        [
            Captured("https://hofkamera.example/hls/cam3/index.m3u8", "<html>404 Not Found</html>"),
            Captured("https://hofkamera.example/hls/cam1/index.m3u8", Master),
        ]);

        Assert.Equal([new Uri("https://hofkamera.example/hls/cam1/index.m3u8")], result.Select(s => s.StreamUrl));
    }

    [Fact]
    public void Classify_ReferencePage_FindsEachCameraOnce()
    {
        var captured = new List<CapturedPlaylist>();
        foreach (var cam in new[] { "cam1", "cam2", "cam3", "cam4" })
        {
            captured.Add(Captured($"https://hofkamera.example/hls/{cam}/index.m3u8", Master));
            captured.Add(Captured($"https://hofkamera.example/hls/{cam}/index.m3u8?cookieCheck=1", Master));
            captured.Add(Captured($"https://hofkamera.example/hls/{cam}/video1_stream.m3u8?session=00000000-0000-0000-0000-000000000000", Media));
        }

        var result = PlaylistClassifier.Classify(captured);

        Assert.Equal(
            ["cam1", "cam2", "cam3", "cam4"],
            result.Select(s => s.StreamUrl.Segments[^2].TrimEnd('/')));
        Assert.All(result, s => Assert.EndsWith("/index.m3u8", s.StreamUrl.AbsoluteUri, StringComparison.Ordinal));
    }
}
