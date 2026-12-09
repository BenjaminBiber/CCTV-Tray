using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

public class HlsPlaylistParserTests
{
    private static readonly Uri Base = new("https://cam.example/hls/cam1/index.m3u8");

    [Fact]
    public void MasterPlaylistPicksSmallestBandwidthAndResolvesUris()
    {
        var playlist = HlsPlaylistParser.Parse(Fixture("master.m3u8"), Base)!;

        Assert.True(playlist.IsMaster);
        Assert.Equal(3, playlist.Variants.Count);
        Assert.Equal(new Uri("https://cam.example/hls/cam1/high/index.m3u8"), playlist.Variants[0].Uri);
        Assert.Equal(new Uri("https://cdn.example/low/index.m3u8?token=a,b"), playlist.Variants[1].Uri);
        Assert.Equal(400_000, playlist.SmallestVariant!.Bandwidth);
        Assert.Equal(new Uri("https://cdn.example/low/index.m3u8?token=a,b"), playlist.SmallestVariant.Uri);
    }

    [Fact]
    public void MediaPlaylistReadsSequenceTargetDurationDiscontinuityAndQueries()
    {
        var playlist = HlsPlaylistParser.Parse(Fixture("media.m3u8"), Base)!;

        Assert.False(playlist.IsMaster);
        Assert.Null(playlist.SmallestVariant);
        Assert.Equal(TimeSpan.FromSeconds(4), playlist.TargetDuration);
        Assert.Equal(1000, playlist.MediaSequence);
        Assert.False(playlist.EndList);
        Assert.Equal([1000L, 1001L, 1002L], playlist.Segments.Select(s => s.Sequence));
        Assert.Equal(TimeSpan.FromSeconds(3.96), playlist.Segments[0].Duration);
        Assert.Equal(new Uri("https://cam.example/hls/cam1/seg_1000.ts?sid=42"), playlist.Segments[0].Uri);
        Assert.Equal(new Uri("https://cam.example/hls/other/seg_1001.ts"), playlist.Segments[1].Uri);
        Assert.Equal([false, false, true], playlist.Segments.Select(s => s.Discontinuity));
    }

    [Fact]
    public void ExtXMapSetsInitSegmentForFollowingSegments()
    {
        const string text = "#EXTM3U\n#EXT-X-VERSION:10\n#EXT-X-TARGETDURATION:3\n#EXT-X-MEDIA-SEQUENCE:17\n"
            + "#EXT-X-MAP:URI=\"a4_video1_init.mp4\"\n#EXTINF:3.362,\na4_video1_seg17.mp4\n"
            + "#EXT-X-MAP:URI=\"b5_init.mp4\",BYTERANGE=\"689@0\"\n#EXTINF:3.32,\nb5_seg18.mp4\n";

        var playlist = HlsPlaylistParser.Parse(text, Base)!;

        Assert.Equal(new Uri("https://cam.example/hls/cam1/a4_video1_init.mp4"), playlist.Segments[0].InitUri);
        Assert.Equal(new Uri("https://cam.example/hls/cam1/b5_init.mp4"), playlist.Segments[1].InitUri);
    }

    [Fact]
    public void TransportStreamSegmentsHaveNoInitSegment()
    {
        var playlist = HlsPlaylistParser.Parse(Fixture("media.m3u8"), Base)!;

        Assert.All(playlist.Segments, s => Assert.Null(s.InitUri));
    }

    [Fact]
    public void CrlfLineEndingsAreAccepted()
    {
        var text = Fixture("media.m3u8").Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);

        var playlist = HlsPlaylistParser.Parse(text, Base)!;

        Assert.Equal(3, playlist.Segments.Count);
        Assert.Equal(new Uri("https://cam.example/hls/cam1/seg_1000.ts?sid=42"), playlist.Segments[0].Uri);
    }

    [Fact]
    public void EndListIsRecognized()
    {
        var playlist = HlsPlaylistParser.Parse("#EXTM3U\n#EXT-X-TARGETDURATION:2\n#EXTINF:2,\na.ts\n#EXT-X-ENDLIST\n", Base)!;

        Assert.True(playlist.EndList);
        Assert.Equal(0, playlist.Segments[0].Sequence);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html></html>")]
    public void NonPlaylistReturnsNull(string text) => Assert.Null(HlsPlaylistParser.Parse(text, Base));

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Motion", "Fixtures", name));
}
