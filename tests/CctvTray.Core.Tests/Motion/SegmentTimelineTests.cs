using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

public class SegmentTimelineTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static HlsSegment Segment(long sequence, double seconds = 2) =>
        new(sequence, TimeSpan.FromSeconds(seconds), new Uri($"https://cam.test/seg{sequence}.ts"), new byte[] { 1 }, false);

    [Fact]
    public void Locate_Empty_ReturnsNull()
    {
        Assert.Null(new SegmentTimeline().Locate(TimeSpan.Zero));
    }

    [Fact]
    public void Locate_FindsSegmentOffsetAndEstimatedTime()
    {
        var timeline = new SegmentTimeline();
        timeline.Add(Segment(1), T0.AddSeconds(2));
        timeline.Add(Segment(2), T0.AddSeconds(4));
        timeline.Add(Segment(3), T0.AddSeconds(6.3));

        var position = timeline.Locate(TimeSpan.FromSeconds(4.5))!;

        Assert.Equal(3, position.Segment.Sequence);
        Assert.Equal(TimeSpan.FromSeconds(0.5), position.Offset);
        Assert.Equal(T0.AddSeconds(6.3), position.ArrivedUtc);
        Assert.Equal(T0.AddSeconds(4.8), position.EstimatedUtc);
        Assert.Equal(TimeSpan.FromSeconds(6), timeline.End);
    }

    [Fact]
    public void Locate_BeyondEnd_ClampsToLastSegment()
    {
        var timeline = new SegmentTimeline();
        timeline.Add(Segment(1), T0);

        var position = timeline.Locate(TimeSpan.FromSeconds(9))!;

        Assert.Equal(1, position.Segment.Sequence);
        Assert.Equal(TimeSpan.FromSeconds(2), position.Offset);
    }

    [Fact]
    public void Add_KeepsOnlyCapacity_OlderTimesMapToOldestHeld()
    {
        var timeline = new SegmentTimeline();
        for (var i = 0; i < SegmentTimeline.Capacity + 2; i++)
        {
            timeline.Add(Segment(i), T0.AddSeconds(2 * (i + 1)));
        }

        var position = timeline.Locate(TimeSpan.FromSeconds(1))!;

        Assert.Equal(2, position.Segment.Sequence);
        Assert.Equal(TimeSpan.Zero, position.Offset);
        Assert.Equal(SegmentTimeline.Capacity + 1, timeline.Latest!.Sequence);
    }

    [Fact]
    public void Reset_StartsAtZeroAgain()
    {
        var timeline = new SegmentTimeline();
        timeline.Add(Segment(1), T0);
        timeline.Reset();
        timeline.Add(Segment(7), T0.AddSeconds(10));

        Assert.Equal(7, timeline.Locate(TimeSpan.FromSeconds(1))!.Segment.Sequence);
        Assert.Equal(TimeSpan.FromSeconds(2), timeline.End);
    }
}
