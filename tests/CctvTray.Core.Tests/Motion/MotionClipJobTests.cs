using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

public class MotionClipJobTests
{
    private static readonly MotionEvent Ended = new()
    {
        Id = Guid.NewGuid(),
        CameraName = "Hof",
        StartUtc = new DateTimeOffset(2026, 12, 8, 11, 0, 0, TimeSpan.Zero),
        EndUtc = new DateTimeOffset(2026, 12, 8, 11, 0, 9, TimeSpan.Zero),
    };

    private static MotionClipJob NewJob() => new(Ended.Id, "a.mp4", "a.track.json");

    [Fact]
    public void ClipBeforeEnd_EndLineCarriesClip()
    {
        var job = NewJob();

        Assert.Null(job.ClipFinished(14000, hasTrack: true));
        var line = job.EventEnded(Ended);

        Assert.Equal("a.mp4", line.ClipFile);
        Assert.Equal("a.track.json", line.TrackFile);
        Assert.Equal(14000, line.ClipDurationMs);
        Assert.Equal(Ended.EndUtc, line.EndUtc);
    }

    [Fact]
    public void ClipAfterEnd_GivesUpdateLine()
    {
        var job = NewJob();

        var end = job.EventEnded(Ended);
        var update = job.ClipFinished(14000, hasTrack: false)!;

        Assert.Null(end.ClipFile);
        Assert.Equal("a.mp4", update.ClipFile);
        Assert.Null(update.TrackFile);
        Assert.Equal(Ended.Id, update.Id);
    }

    [Fact]
    public void FailedClip_LeavesEventWithImageOnly()
    {
        var job = NewJob();

        var end = job.EventEnded(Ended);

        Assert.Null(job.ClipFinished(null, hasTrack: false));
        Assert.Null(end.ClipFile);
        Assert.Null(NewJob().ClipFinished(null, false));
        var other = NewJob();
        other.ClipFinished(null, false);
        Assert.Null(other.EventEnded(Ended).ClipFile);
    }
}
