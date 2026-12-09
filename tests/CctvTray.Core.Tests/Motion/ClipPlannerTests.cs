using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

public class ClipPlannerTests
{
    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    private static HlsSegment Segment(long sequence, double seconds = 2, bool discontinuity = false) =>
        new(sequence, S(seconds), new Uri($"https://cam.test/seg{sequence}.ts"), new byte[] { (byte)sequence }, discontinuity);

    /// <summary>Fügt Segmente 0…count-1 an und meldet je Segment das Bild an seinem Beginn als analysiert.</summary>
    private static List<ClipSegments> Feed(ClipPlanner planner, long from, int count, double seconds = 2)
    {
        var done = new List<ClipSegments>();
        for (var sequence = from; sequence < from + count; sequence++)
        {
            if (planner.Add(Segment(sequence, seconds)) is { } clip)
            {
                done.Add(clip);
            }
        }

        return done;
    }

    [Fact]
    public void WithoutEvent_HoldsAtLeastPreRollBeforeAnalyzedFrame()
    {
        var planner = new ClipPlanner();
        Feed(planner, 0, 10);
        planner.Observe(S(17.5));

        // Bild bei 17,5 s braucht 12,5 s … 17,5 s: Segmente ab [12, 14) bleiben, ältere fallen weg.
        Assert.Equal([6L, 7, 8, 9], planner.HeldSequences);
        Assert.False(planner.Recording);
    }

    [Fact]
    public void Start_TakesYoungestSegmentCoveringPreRoll()
    {
        var planner = new ClipPlanner();
        Feed(planner, 100, 6);

        var start = planner.Start(S(10.5));

        // 10,5 − 5 = 5,5 s liegt in [4, 6) = Segment 102.
        Assert.Equal(S(4), start);
        Assert.True(planner.Recording);
        Assert.Equal([102L, 103, 104, 105], planner.HeldSequences);
    }

    [Fact]
    public void Start_WithShortHistory_StartsAtOldestHeld()
    {
        var planner = new ClipPlanner();
        Feed(planner, 0, 2);

        Assert.Equal(TimeSpan.Zero, planner.Start(S(3)));
    }

    [Fact]
    public void Start_WithoutSegments_ReturnsNull()
    {
        Assert.Null(new ClipPlanner().Start(S(1)));
    }

    [Fact]
    public void Stop_EndsWithSegmentContainingLastFrame()
    {
        var planner = new ClipPlanner();
        Feed(planner, 0, 6);
        planner.Start(S(10.5));
        Feed(planner, 6, 3);

        var clip = planner.Stop(S(15))!;

        // Clip [4, 16): Segmente 2…7; Segment 8 ([16, 18)) liegt nach dem letzten Bild.
        Assert.Equal([2L, 3, 4, 5, 6, 7], clip.Segments.Select(s => s.Sequence));
        Assert.Equal(S(4), clip.StreamStart);
        Assert.Equal(S(12), clip.Duration);
        Assert.False(clip.Capped);
        Assert.False(planner.Recording);
        Assert.Null(planner.Stop(S(16)));
    }

    [Fact]
    public void Stop_WithoutTime_TakesAllHeldSegments()
    {
        var planner = new ClipPlanner();
        Feed(planner, 0, 4);
        planner.Start(S(6));

        Assert.Equal([0L, 1, 2, 3], planner.Stop(null)!.Segments.Select(s => s.Sequence));
    }

    [Fact]
    public void LongEvent_IsCappedAt60Seconds_EventContinues()
    {
        var planner = new ClipPlanner();
        Feed(planner, 0, 6);
        planner.Start(S(10.5));

        // Clip beginnt bei 4 s; mit Segment 32 ([64, 66)) wären es 62 s.
        var done = Feed(planner, 6, 40);

        var clip = Assert.Single(done);
        Assert.True(clip.Capped);
        Assert.Equal(S(60), clip.Duration);
        Assert.Equal(2, clip.Segments[0].Sequence);
        Assert.Equal(31, clip.Segments[^1].Sequence);
        Assert.False(planner.Recording);
        Assert.Null(planner.Stop(S(90)));
        Assert.True(planner.HeldDuration <= planner.MaxDuration + S(2));
    }

    [Fact]
    public void Discontinuity_EndsClipCleanlyBeforeNewSegment()
    {
        var planner = new ClipPlanner();
        Feed(planner, 0, 6);
        planner.Start(S(10.5));
        Feed(planner, 6, 1);

        var clip = planner.Add(Segment(50, discontinuity: true))!;

        Assert.Equal([2L, 3, 4, 5, 6], clip.Segments.Select(s => s.Sequence));
        Assert.False(clip.Capped);
        Assert.False(planner.Recording);
        Assert.Equal([50L], planner.HeldSequences);
        Assert.Null(planner.ClipTime(S(1)));
    }

    [Fact]
    public void Discontinuity_WithoutEvent_StartsNewTimeline()
    {
        var planner = new ClipPlanner();
        Feed(planner, 0, 3);

        Assert.Null(planner.Add(Segment(9, discontinuity: true)));
        Assert.Equal(TimeSpan.Zero, planner.Start(S(1)));
        Assert.Equal([9L], planner.HeldSequences);
    }

    [Fact]
    public void Memory_StaysBelowMaxDuration_WhenAnalysisStalls()
    {
        var planner = new ClipPlanner();

        Feed(planner, 0, 100);

        Assert.True(planner.HeldDuration <= planner.MaxDuration + S(2), planner.HeldDuration.ToString());
    }

    [Fact]
    public void VaryingDurations_UseExtinfSums()
    {
        var planner = new ClipPlanner();
        planner.Add(Segment(1, 4));
        planner.Add(Segment(2, 1));
        planner.Add(Segment(3, 1));
        planner.Add(Segment(4, 4));

        // Bild bei 6,5 s: Vorlauf bis 1,5 s → Segment 1 ([0, 4)).
        Assert.Equal(TimeSpan.Zero, planner.Start(S(6.5)));
        var clip = planner.Stop(S(5.5))!;
        Assert.Equal([1L, 2, 3], clip.Segments.Select(s => s.Sequence));
        Assert.Equal(S(6), clip.Duration);
    }

    [Fact]
    public void ClipTime_MapsAnalysisFrameToClipTime()
    {
        var planner = new ClipPlanner();
        Feed(planner, 0, 6);
        var start = planner.Start(S(10.5))!.Value;
        Feed(planner, 6, 2);
        var clip = planner.Stop(S(15))!;

        // Bild Nr. 21 (10,5 s) liegt in Segment 5 ([10, 12)) bei +0,5 s; davor im Clip: Segmente 2–4 = 6 s.
        var frameTime = 21 * MotionFfmpegArguments.FrameInterval;
        var bySegments = clip.Segments.TakeWhile(s => s.Sequence < 5).Aggregate(TimeSpan.Zero, (sum, s) => sum + s.Duration) + S(0.5);

        Assert.Equal(bySegments, planner.ClipTime(frameTime));
        Assert.Equal(MotionTrack.ClipTimeOf(21, start), planner.ClipTime(frameTime));
        Assert.Null(planner.ClipTime(S(3)));
    }

    [Fact]
    public void FragmentedMp4_KeepsInitOfFirstSegment()
    {
        var planner = new ClipPlanner();
        var init = new byte[] { 9, 9 };
        for (var i = 0; i < 4; i++)
        {
            planner.Add(Segment(i) with { InitUri = new Uri("https://cam.test/init.mp4"), Init = init });
        }

        planner.Start(S(6));
        var clip = planner.Stop(null)!;

        Assert.True(clip.IsFragmentedMp4);
        Assert.Equal(init, clip.Init.ToArray());
        Assert.Equal(4, clip.Bytes);
    }
}
