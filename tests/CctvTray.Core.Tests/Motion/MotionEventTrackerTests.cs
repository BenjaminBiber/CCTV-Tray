using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

public class MotionEventTrackerTests
{
    private static readonly Guid Camera = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset T0 = new(2026, 12, 8, 11, 30, 5, TimeSpan.Zero);

    [Fact]
    public void Start_SetsCameraTimesAndImagePaths()
    {
        var tracker = new MotionEventTracker(Camera, TimeZoneInfo.Utc);

        var started = tracker.Start("Hof/Tor", T0, 0.04);

        Assert.NotEqual(Guid.Empty, started.Id);
        Assert.Equal(Camera, started.CameraId);
        Assert.Equal("Hof/Tor", started.CameraName);
        Assert.Equal(T0, started.StartUtc);
        Assert.Null(started.EndUtc);
        Assert.Equal(0.04, started.Peak);
        Assert.Equal(Path.Combine("2026-12-08", "Hof_Tor_113005.jpg"), started.ImageFile);
        Assert.Equal(Path.Combine("2026-12-08", "Hof_Tor_113005_thumb.jpg"), started.ThumbFile);
    }

    [Fact]
    public void ClipFilesOf_SitNextToImage()
    {
        var tracker = new MotionEventTracker(Camera, TimeZoneInfo.Utc);
        var started = tracker.Start("Hof/Tor", T0, 0.04);

        var (clip, track) = tracker.ClipFilesOf(started);

        Assert.Equal(Path.Combine("2026-12-08", "Hof_Tor_113005.mp4"), clip);
        Assert.Equal(Path.Combine("2026-12-08", "Hof_Tor_113005.track.json"), track);
    }

    [Fact]
    public void Observe_KeepsPeak_EndClosesWithSameId()
    {
        var tracker = new MotionEventTracker(Camera, TimeZoneInfo.Utc);
        var started = tracker.Start("CAM", T0, 0.02);
        tracker.Observe(0.09);
        tracker.Observe(0.05);

        var ended = tracker.End(T0.AddSeconds(8))!;

        Assert.Equal(started.Id, ended.Id);
        Assert.Equal(0.09, ended.Peak);
        Assert.Equal(T0.AddSeconds(8), ended.EndUtc);
        Assert.Null(tracker.Current);
        Assert.Null(tracker.End(T0.AddSeconds(9)));
    }

    [Fact]
    public void End_BeforeStart_IsClampedToStart()
    {
        var tracker = new MotionEventTracker(Camera, TimeZoneInfo.Utc);
        tracker.Start("CAM", T0, 0.02);

        Assert.Equal(T0, tracker.End(T0.AddSeconds(-1))!.EndUtc);
    }

    [Fact]
    public void DropImages_ClearsPaths()
    {
        var tracker = new MotionEventTracker(Camera, TimeZoneInfo.Utc);
        tracker.Start("CAM", T0, 0.02);

        tracker.DropImages();

        Assert.Null(tracker.Current!.ImageFile);
        Assert.Null(tracker.Current.ThumbFile);
    }

    [Fact]
    public void Observe_WithoutEvent_DoesNothing()
    {
        var tracker = new MotionEventTracker(Camera);
        tracker.Observe(0.5);
        tracker.DropImages();

        Assert.Null(tracker.Current);
    }
}
