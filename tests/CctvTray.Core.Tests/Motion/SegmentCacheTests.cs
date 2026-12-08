using CctvTray.Core.Motion;
using Microsoft.Extensions.Time.Testing;

namespace CctvTray.Core.Tests.Motion;

public class SegmentCacheTests
{
    private static readonly Uri A = new("https://cam.example/a.ts");
    private static readonly Uri B = new("https://cam.example/b.ts");
    private static readonly Uri C = new("https://cam.example/c.ts");

    [Fact]
    public void StoredSegmentIsReturnedWithContentType()
    {
        var cache = new SegmentCache(new FakeTimeProvider());
        cache.Put(A, new byte[] { 1, 2, 3 }, "video/mp2t");

        Assert.True(cache.TryGet(A, out var hit));
        Assert.Equal(new byte[] { 1, 2, 3 }, hit.Bytes.ToArray());
        Assert.Equal("video/mp2t", hit.ContentType);
        Assert.False(cache.TryGet(B, out _));
    }

    [Fact]
    public void EntriesExpireAfterThirtySeconds()
    {
        var time = new FakeTimeProvider();
        var cache = new SegmentCache(time);
        cache.Put(A, new byte[10], null);

        time.Advance(TimeSpan.FromSeconds(29));
        Assert.True(cache.TryGet(A, out _));
        time.Advance(TimeSpan.FromSeconds(1));
        Assert.False(cache.TryGet(A, out _));
        Assert.Equal(0, cache.Size);
    }

    [Fact]
    public void LeastRecentlyUsedIsEvictedOverLimit()
    {
        var cache = new SegmentCache(new FakeTimeProvider(), TimeSpan.FromSeconds(30), maxBytes: 20);
        cache.Put(A, new byte[8], null);
        cache.Put(B, new byte[8], null);
        Assert.True(cache.TryGet(A, out _));

        cache.Put(C, new byte[8], null);

        Assert.True(cache.TryGet(A, out _));
        Assert.False(cache.TryGet(B, out _));
        Assert.True(cache.TryGet(C, out _));
        Assert.Equal(16, cache.Size);
    }

    [Fact]
    public void ReplacingAnEntryKeepsSizeCorrect()
    {
        var cache = new SegmentCache(new FakeTimeProvider());
        cache.Put(A, new byte[8], null);
        cache.Put(A, new byte[5], null);

        Assert.Equal(5, cache.Size);
    }

    [Fact]
    public void DefaultLimitIs64Megabytes() => Assert.Equal(64L * 1024 * 1024, SegmentCache.DefaultMaxBytes);

    [Fact]
    public void SegmentLargerThanLimitIsNotStored()
    {
        var cache = new SegmentCache(new FakeTimeProvider(), TimeSpan.FromSeconds(30), maxBytes: 4);
        cache.Put(A, new byte[5], null);

        Assert.False(cache.TryGet(A, out _));
    }
}
