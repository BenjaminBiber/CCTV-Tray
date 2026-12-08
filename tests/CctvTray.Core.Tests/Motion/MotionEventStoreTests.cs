using CctvTray.Core.Motion;
using Microsoft.Extensions.Time.Testing;

namespace CctvTray.Core.Tests.Motion;

public sealed class MotionEventStoreTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cctvtray-motion-" + Guid.NewGuid().ToString("N"));
    private readonly MotionEventStore _store;
    private readonly FakeTimeProvider _time = new(Now);

    public MotionEventStoreTests() => _store = new MotionEventStore(_dir, new PhysicalMotionFileSystem());

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private MotionEvent NewEvent(DateTimeOffset start, int imageBytes = 0, string camera = "Ziegen")
    {
        var image = MotionEventStore.ImageFileName(camera, start.UtcDateTime, thumbnail: false);
        var thumb = MotionEventStore.ImageFileName(camera, start.UtcDateTime, thumbnail: true);
        if (imageBytes > 0)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_store.GetFullPath(image))!);
            File.WriteAllBytes(_store.GetFullPath(image), new byte[imageBytes]);
            File.WriteAllBytes(_store.GetFullPath(thumb), new byte[10]);
        }

        return new MotionEvent
        {
            Id = Guid.NewGuid(), CameraId = Guid.NewGuid(), CameraName = camera, StartUtc = start, Peak = 0.02,
            ImageFile = image, ThumbFile = thumb,
        };
    }

    [Fact]
    public void ResolveFolder_UsesHomeOrPictures()
    {
        Assert.Equal(Path.Combine(@"C:\home", "Bewegung"), MotionEventStore.ResolveFolder(@"C:\home", @"C:\Pics"));
        Assert.Equal(Path.Combine(@"C:\Pics", "CCTV Tray", "Bewegung"), MotionEventStore.ResolveFolder(null, @"C:\Pics"));
    }

    [Fact]
    public void ImageFileName_FollowsPattern()
    {
        var start = new DateTime(2026, 12, 8, 7, 5, 9);

        Assert.Equal(Path.Combine("2026-12-08", "Zie_gen_070509.jpg"), MotionEventStore.ImageFileName("Zie:gen", start, false));
        Assert.Equal(Path.Combine("2026-12-08", "Ziegen_070509_thumb.jpg"), MotionEventStore.ImageFileName("Ziegen", start, true));
    }

    [Fact]
    public async Task Load_WithoutIndex_IsEmpty()
    {
        Assert.Empty(await _store.LoadAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StartAndEndLines_AreMerged_NewestFirst()
    {
        var ct = TestContext.Current.CancellationToken;
        var older = NewEvent(Now.AddMinutes(-10));
        var newer = NewEvent(Now.AddMinutes(-1));
        await _store.AppendStartAsync(older, ct);
        await _store.AppendStartAsync(newer, ct);
        await _store.AppendEndAsync(older with { EndUtc = Now.AddMinutes(-9), Peak = 0.4 }, ct);

        var events = await _store.LoadAsync(ct);

        Assert.Equal(3, File.ReadAllLines(_store.IndexPath).Length);
        Assert.Equal([newer.Id, older.Id], events.Select(e => e.Id));
        Assert.Null(events[0].EndUtc);
        Assert.Equal(Now.AddMinutes(-9), events[1].EndUtc);
        Assert.Equal(0.4, events[1].Peak);
        Assert.Equal(older.ImageFile, events[1].ImageFile);
    }

    [Fact]
    public async Task AppendEnd_WithoutEnd_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _store.AppendEndAsync(NewEvent(Now), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task BrokenIndex_IsMovedToBak()
    {
        var ct = TestContext.Current.CancellationToken;
        await _store.AppendStartAsync(NewEvent(Now), ct);
        await File.AppendAllTextAsync(_store.IndexPath, "{ kaputt\n", ct);

        var events = await _store.LoadAsync(ct);

        Assert.Empty(events);
        Assert.False(File.Exists(_store.IndexPath));
        Assert.Contains("kaputt", await File.ReadAllTextAsync(_store.BackupPath, ct));
        await _store.AppendStartAsync(NewEvent(Now), ct);
        Assert.Single(await _store.LoadAsync(ct));
    }

    [Fact]
    public async Task DeleteAll_RemovesEventsAndImages()
    {
        var ct = TestContext.Current.CancellationToken;
        var e = NewEvent(Now, imageBytes: 100);
        await _store.AppendStartAsync(e, ct);

        await _store.DeleteAllAsync(ct);

        Assert.Empty(await _store.LoadAsync(ct));
        Assert.False(File.Exists(_store.GetFullPath(e.ImageFile!)));
        Assert.False(File.Exists(_store.GetFullPath(e.ThumbFile!)));
    }

    [Fact]
    public async Task Retention_DeletesOlderThanRetentionDays_WithImages()
    {
        var ct = TestContext.Current.CancellationToken;
        var old = NewEvent(Now.AddDays(-7).AddMinutes(-1), imageBytes: 100, camera: "Alt");
        var fresh = NewEvent(Now.AddDays(-6), imageBytes: 100, camera: "Neu");
        await _store.AppendStartAsync(old, ct);
        await _store.AppendStartAsync(fresh, ct);

        var removed = await new MotionRetention(_store, _time).RunAsync(7, 500, ct);

        Assert.Equal(1, removed);
        Assert.Equal([fresh.Id], (await _store.LoadAsync(ct)).Select(e => e.Id));
        Assert.False(File.Exists(_store.GetFullPath(old.ImageFile!)));
        Assert.False(File.Exists(_store.GetFullPath(old.ThumbFile!)));
        Assert.True(File.Exists(_store.GetFullPath(fresh.ImageFile!)));
    }

    [Fact]
    public async Task Retention_DeletesOldestFirst_UntilWithinSize()
    {
        var ct = TestContext.Current.CancellationToken;
        const int fourMb = 4 * 1024 * 1024;
        var events = Enumerable.Range(0, 4)
            .Select(i => NewEvent(Now.AddHours(-4 + i), imageBytes: fourMb, camera: $"Cam{i}"))
            .ToList();
        foreach (var e in events)
        {
            await _store.AppendStartAsync(e, ct);
        }

        var removed = await new MotionRetention(_store, _time).RunAsync(7, 10, ct);

        Assert.Equal(2, removed);
        Assert.Equal([events[3].Id, events[2].Id], (await _store.LoadAsync(ct)).Select(e => e.Id));
        Assert.False(File.Exists(_store.GetFullPath(events[0].ImageFile!)));
        Assert.False(File.Exists(_store.GetFullPath(events[1].ImageFile!)));
        Assert.True(File.Exists(_store.GetFullPath(events[2].ImageFile!)));
    }

    [Fact]
    public async Task Retention_NothingToDo_KeepsIndex()
    {
        var ct = TestContext.Current.CancellationToken;
        await _store.AppendStartAsync(NewEvent(Now), ct);
        _time.Advance(TimeSpan.FromDays(6));

        Assert.Equal(0, await new MotionRetention(_store, _time).RunAsync(7, 500, ct));
        Assert.Single(await _store.LoadAsync(ct));

        _time.Advance(TimeSpan.FromDays(2));
        Assert.Equal(1, await new MotionRetention(_store, _time).RunAsync(7, 500, ct));
    }
}
