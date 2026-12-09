using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

public class SimulatedLivePlaylistTests
{
    private static readonly Uri Base = new("http://127.0.0.1:5000/clip/index.m3u8");

    private static HlsPlaylist Vod(int segments)
    {
        var text = "#EXTM3U\n#EXT-X-TARGETDURATION:2\n#EXT-X-MEDIA-SEQUENCE:0\n"
            + string.Concat(Enumerable.Range(0, segments).Select(i => $"#EXTINF:2.000,\nseg_{i:000}.ts\n"))
            + "#EXT-X-ENDLIST\n";
        return HlsPlaylistParser.Parse(text, Base)!;
    }

    private static HlsPlaylist Live(int segments, double seconds) =>
        HlsPlaylistParser.Parse(SimulatedLivePlaylist.Build(Vod(segments), TimeSpan.FromSeconds(seconds)), Base)!;

    [Fact]
    public void BeforeFirstSegmentEnds_IsEmptyLivePlaylist()
    {
        var live = Live(5, 1.9);

        Assert.Empty(live.Segments);
        Assert.False(live.EndList);
        Assert.Equal(TimeSpan.FromSeconds(2), live.TargetDuration);
    }

    [Fact]
    public void SegmentAppearsOnceItsTimeHasPassed()
    {
        var live = Live(5, 4.0);

        Assert.Equal([0L, 1L], live.Segments.Select(s => s.Sequence));
        Assert.Equal(new Uri(Base, "seg_001.ts"), live.Segments[1].Uri);
    }

    [Fact]
    public void Window_SlidesWithMediaSequence()
    {
        var live = Live(20, 20.5);

        Assert.Equal(SimulatedLivePlaylist.Window, live.Segments.Count);
        Assert.Equal(4, live.MediaSequence);
        Assert.Equal([4L, 5L, 6L, 7L, 8L, 9L], live.Segments.Select(s => s.Sequence));
    }

    [Fact]
    public void FragmentedMp4_KeepsInitSegment()
    {
        var vod = HlsPlaylistParser.Parse(
            "#EXTM3U\n#EXT-X-TARGETDURATION:2\n#EXT-X-MAP:URI=\"init.mp4\"\n"
            + string.Concat(Enumerable.Range(0, 10).Select(i => $"#EXTINF:2.000,\nseg_{i:000}.m4s\n"))
            + "#EXT-X-ENDLIST\n",
            Base)!;

        var live = HlsPlaylistParser.Parse(SimulatedLivePlaylist.Build(vod, TimeSpan.FromSeconds(16)), Base)!;

        Assert.All(live.Segments, s => Assert.Equal(new Uri(Base, "init.mp4"), s.InitUri));
    }

    [Fact]
    public void AfterClipEnd_StaysAtLastWindowWithoutEndList()
    {
        var live = Live(8, 1000);

        Assert.Equal(7, live.Segments[^1].Sequence);
        Assert.False(live.EndList);
    }

    [Fact]
    public void Loop_RepeatsClipWithDiscontinuityAndRisingSequence()
    {
        var text = SimulatedLivePlaylist.Build(Vod(4), TimeSpan.FromSeconds(20.5), loop: true);
        var live = HlsPlaylistParser.Parse(text, Base)!;

        Assert.Equal([4L, 5L, 6L, 7L, 8L, 9L], live.Segments.Select(s => s.Sequence));
        Assert.Equal(new Uri(Base, "seg_000.ts"), live.Segments[0].Uri);
        Assert.Equal(new Uri(Base, "seg_001.ts"), live.Segments[^1].Uri);
        Assert.Equal(1, text.Split("#EXT-X-DISCONTINUITY\n").Length - 1);
        Assert.False(live.EndList);
    }
}
