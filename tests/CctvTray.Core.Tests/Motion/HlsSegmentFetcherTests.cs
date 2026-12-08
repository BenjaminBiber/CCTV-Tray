using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using CctvTray.Core.Motion;
using CctvTray.Core.Playback;
using CctvTray.Core.Tests.Playback;
using Microsoft.Extensions.Time.Testing;

namespace CctvTray.Core.Tests.Motion;

public class HlsSegmentFetcherTests
{
    private const string Root = "https://cam.example/hls/cam1/";
    private static readonly Uri Master = new(Root + "index.m3u8");
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<string, string> _routes = new();
    private readonly FakeTimeProvider _time = new();
    private readonly SegmentCache _cache;
    private readonly FakeUpstreamHandler _handler;
    private readonly StreamProxy _proxy;
    private readonly HlsSegmentFetcher _fetcher;

    public HlsSegmentFetcherTests()
    {
        _cache = new SegmentCache(_time);
        _handler = new FakeUpstreamHandler((request, _) =>
        {
            var url = request.RequestUri!.AbsoluteUri;
            if (!_routes.TryGetValue(url, out var body))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { RequestMessage = request });
            }

            var type = url.Contains(".m3u8", StringComparison.Ordinal) ? "application/vnd.apple.mpegurl" : "video/mp2t";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = new StringContent(body, Encoding.UTF8, MediaTypeHeaderValue.Parse(type)),
            });
        });
        var whitelist = new ProxyWhitelist();
        whitelist.Reset([Master]);
        _proxy = new StreamProxy(whitelist, () => _handler, StreamProxy.DefaultTimeout) { SegmentCache = _cache };
        _fetcher = new HlsSegmentFetcher(_proxy, _time);

        _routes[Master.AbsoluteUri] = "#EXTM3U\n#EXT-X-STREAM-INF:BANDWIDTH=900000\nhigh.m3u8\n#EXT-X-STREAM-INF:BANDWIDTH=200000\nlow.m3u8\n";
    }

    [Fact]
    public async Task DeliversEachSegmentOnceInOrderFromSmallestVariant()
    {
        Media(1, 2);
        await using var e = Start();

        var first = await Next(e);
        var second = await Next(e);

        Assert.Equal(1, first.Segment!.Sequence);
        Assert.Equal("seg1", Encoding.UTF8.GetString(first.Segment.Bytes.Span));
        Assert.Equal(2, second.Segment!.Sequence);
        Assert.False(first.Segment.Discontinuity);
        Assert.False(second.Segment.Discontinuity);
        Assert.DoesNotContain(_handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("high.m3u8", StringComparison.Ordinal));

        var pending = e.MoveNextAsync().AsTask();
        Media(1, 2, 3);
        _time.Advance(TimeSpan.FromSeconds(2));
        Assert.True(await pending.WaitAsync(Wait, TestContext.Current.CancellationToken));
        Assert.Equal(3, e.Current.Segment!.Sequence);
        Assert.Single(_handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("seg1.ts", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PollsAtHalfTheTargetDuration()
    {
        Media(1);
        await using var e = Start();
        await Next(e);
        var pending = e.MoveNextAsync().AsTask();
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal(1, PlaylistPolls());

        _time.Advance(TimeSpan.FromSeconds(2) - TimeSpan.FromMilliseconds(1));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal(1, PlaylistPolls());

        _time.Advance(TimeSpan.FromMilliseconds(1));
        await WaitForPolls(2);
        Assert.False(pending.IsCompleted);

        Media(1, 2);
        _time.Advance(TimeSpan.FromSeconds(2));
        Assert.True(await pending.WaitAsync(Wait, TestContext.Current.CancellationToken));
        Assert.Equal(2, e.Current.Segment!.Sequence);
    }

    [Fact]
    public async Task SequenceGapIsReportedAsDiscontinuity()
    {
        Media(1);
        await using var e = Start();
        await Next(e);

        var pending = e.MoveNextAsync().AsTask();
        Media(5, 6);
        _time.Advance(TimeSpan.FromSeconds(2));
        Assert.True(await pending.WaitAsync(Wait, TestContext.Current.CancellationToken));

        Assert.Equal(5, e.Current.Segment!.Sequence);
        Assert.True(e.Current.Segment.Discontinuity);
        Assert.False((await Next(e)).Segment!.Discontinuity);
    }

    [Fact]
    public async Task PlaylistRestartWithSmallerSequenceStartsOver()
    {
        Media(100, 101);
        await using var e = Start();
        await Next(e);
        await Next(e);

        var pending = e.MoveNextAsync().AsTask();
        Media(0, 1);
        _time.Advance(TimeSpan.FromSeconds(2));
        Assert.True(await pending.WaitAsync(Wait, TestContext.Current.CancellationToken));

        Assert.Equal(0, e.Current.Segment!.Sequence);
        Assert.True(e.Current.Segment.Discontinuity);
        Assert.Equal(1, (await Next(e)).Segment!.Sequence);
    }

    [Fact]
    public async Task FragmentedMp4LoadsInitOnceAndAttachesIt()
    {
        _routes[Root + "low.m3u8"] = "#EXTM3U\n#EXT-X-TARGETDURATION:3\n#EXT-X-MEDIA-SEQUENCE:7\n#EXT-X-MAP:URI=\"init.mp4\"\n"
            + "#EXTINF:3.0,\nseg7.mp4\n#EXTINF:3.0,\nseg8.mp4\n";
        _routes[Root + "init.mp4"] = "init";
        _routes[Root + "seg7.mp4"] = "seg7";
        _routes[Root + "seg8.mp4"] = "seg8";
        await using var e = Start();

        var first = (await Next(e)).Segment!;
        var second = (await Next(e)).Segment!;

        Assert.True(first.IsFragmentedMp4);
        Assert.Equal(new Uri(Root + "init.mp4"), first.InitUri);
        Assert.Equal("init", Encoding.UTF8.GetString(first.Init.Span));
        Assert.Equal("init", Encoding.UTF8.GetString(second.Init.Span));
        Assert.False(second.Discontinuity);
        Assert.Single(_handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("init.mp4", StringComparison.Ordinal));
        Assert.True(_cache.TryGet(new Uri(Root + "init.mp4"), out _));
    }

    [Fact]
    public async Task ChangedInitSegmentIsADiscontinuity()
    {
        _routes[Root + "low.m3u8"] = "#EXTM3U\n#EXT-X-TARGETDURATION:3\n#EXT-X-MEDIA-SEQUENCE:7\n#EXT-X-MAP:URI=\"a.mp4\"\n"
            + "#EXTINF:3.0,\nseg7.mp4\n#EXT-X-MAP:URI=\"b.mp4\"\n#EXTINF:3.0,\nseg8.mp4\n";
        _routes[Root + "a.mp4"] = "a";
        _routes[Root + "b.mp4"] = "b";
        _routes[Root + "seg7.mp4"] = "seg7";
        _routes[Root + "seg8.mp4"] = "seg8";
        await using var e = Start();

        await Next(e);
        var second = (await Next(e)).Segment!;

        Assert.True(second.Discontinuity);
        Assert.Equal("b", Encoding.UTF8.GetString(second.Init.Span));
    }

    [Fact]
    public async Task TransportStreamSegmentsHaveNoInit()
    {
        Media(1);
        await using var e = Start();

        var segment = (await Next(e)).Segment!;

        Assert.False(segment.IsFragmentedMp4);
        Assert.True(segment.Init.IsEmpty);
    }

    [Fact]
    public async Task ResumeAfterSkipsAlreadyProcessedSegments()
    {
        Media(1, 2, 3);
        await using var e = _fetcher.ReadAsync(Master, 2, TestContext.Current.CancellationToken)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);

        Assert.Equal(3, (await Next(e)).Segment!.Sequence);
        Assert.DoesNotContain(_handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("seg2.ts", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ResumeAfterBeyondRestartedPlaylistStartsOver()
    {
        Media(0, 1);
        await using var e = _fetcher.ReadAsync(Master, 50, TestContext.Current.CancellationToken)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);

        Assert.Equal(0, (await Next(e)).Segment!.Sequence);
    }

    [Fact]
    public async Task MissingSegmentIsAnErrorResultAndNextIsDiscontinuous()
    {
        Media(1, 2, 3);
        _routes.TryRemove(Root + "seg2.ts", out _);
        await using var e = Start();

        Assert.Equal(1, (await Next(e)).Segment!.Sequence);
        var error = await Next(e);
        var third = await Next(e);

        Assert.Null(error.Segment);
        Assert.Equal("status 404", error.Error);
        Assert.Equal(3, third.Segment!.Sequence);
        Assert.True(third.Segment.Discontinuity);
    }

    [Fact]
    public async Task UnreachablePlaylistEndsWithError()
    {
        _routes.Clear();
        await using var e = Start();

        var result = await Next(e);

        Assert.Null(result.Segment);
        Assert.Equal("status 404", result.Error);
        Assert.False(await e.MoveNextAsync());
    }

    [Fact]
    public async Task KeepsTheLastThreeSegmentsAndFillsTheCache()
    {
        Media(1, 2, 3, 4);
        await using var e = Start();
        for (var i = 0; i < 4; i++)
        {
            await Next(e);
        }

        Assert.Equal([2L, 3L, 4L], _fetcher.Recent.Select(s => s.Sequence));
        Assert.True(_cache.TryGet(new Uri(Root + "seg4.ts"), out var cached));
        Assert.Equal("seg4", Encoding.UTF8.GetString(cached.Bytes.Span));
        Assert.StartsWith("video/mp2t", cached.ContentType, StringComparison.Ordinal);
        Assert.False(_cache.TryGet(new Uri(Root + "low.m3u8"), out _));
        Assert.Equal(0, _proxy.CacheHits);
    }

    [Fact]
    public async Task CancellationEndsTheEnumerationWithoutHanging()
    {
        Media(1);
        using var cts = new CancellationTokenSource();
        await using var e = _fetcher.ReadAsync(Master, cts.Token).GetAsyncEnumerator(cts.Token);
        await Next(e);

        var pending = e.MoveNextAsync().AsTask();
        await Task.Delay(50, TestContext.Current.CancellationToken);
        await cts.CancelAsync();

        Assert.False(await pending.WaitAsync(Wait, TestContext.Current.CancellationToken));
    }

    private IAsyncEnumerator<HlsFetchResult> Start() =>
        _fetcher.ReadAsync(Master, TestContext.Current.CancellationToken).GetAsyncEnumerator(TestContext.Current.CancellationToken);

    private static async Task<HlsFetchResult> Next(IAsyncEnumerator<HlsFetchResult> e)
    {
        Assert.True(await e.MoveNextAsync().AsTask().WaitAsync(Wait, TestContext.Current.CancellationToken));
        return e.Current;
    }

    private void Media(params long[] sequences)
    {
        var text = new StringBuilder($"#EXTM3U\n#EXT-X-TARGETDURATION:4\n#EXT-X-MEDIA-SEQUENCE:{sequences[0]}\n");
        foreach (var n in sequences)
        {
            text.Append($"#EXTINF:4.0,\nseg{n}.ts\n");
            _routes[Root + $"seg{n}.ts"] = $"seg{n}";
        }

        _routes[Root + "low.m3u8"] = text.ToString();
    }

    private int PlaylistPolls() =>
        _handler.Requests.ToArray().Count(r => r.RequestUri!.AbsolutePath.EndsWith("low.m3u8", StringComparison.Ordinal));

    private async Task WaitForPolls(int count)
    {
        var deadline = DateTime.UtcNow + Wait;
        while (PlaylistPolls() < count)
        {
            Assert.True(DateTime.UtcNow < deadline, $"erwartet {count} Abfragen, gesehen {PlaylistPolls()}");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }
}
