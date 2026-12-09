using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

public class MotionTrackTests
{
    [Fact]
    public void ClipTimeOf_UsesFrameIntervalMinusClipStart()
    {
        // Bild 21 bei 2 fps = 10,5 s Dekoder-Zeit; Clip beginnt bei 4 s.
        Assert.Equal(TimeSpan.FromSeconds(6.5), MotionTrack.ClipTimeOf(21, TimeSpan.FromSeconds(4)));
        Assert.True(MotionTrack.ClipTimeOf(1, TimeSpan.FromSeconds(4)) < TimeSpan.Zero);
    }

    [Fact]
    public void Serialize_WritesOffsetMsAndRelativeBox_UpToClipLength()
    {
        var track = new MotionTrack();
        track.Add(TimeSpan.FromSeconds(-0.5), new MotionBox(0, 0, 1, 1));
        track.Add(TimeSpan.FromSeconds(6.5), new MotionBox(0.25, 0.5, 0.125, 0.0625));
        track.Add(TimeSpan.FromSeconds(7), new MotionBox(0.3, 0.5, 0.125, 0.0625));
        track.Add(TimeSpan.FromSeconds(12.5), new MotionBox(0.9, 0.9, 0.1, 0.1));

        var json = track.Serialize(TimeSpan.FromSeconds(12));

        Assert.Equal(
            """{"version":1,"points":[{"offsetMs":6500,"x":0.25,"y":0.5,"width":0.125,"height":0.0625},{"offsetMs":7000,"x":0.3,"y":0.5,"width":0.125,"height":0.0625}]}""",
            json);
    }

    [Fact]
    public void Parse_RoundTrips_AndRejectsGarbage()
    {
        var track = new MotionTrack();
        track.Add(TimeSpan.FromMilliseconds(5000), new MotionBox(0.1, 0.2, 0.3, 0.4));

        var points = MotionTrack.Parse(track.Serialize(TimeSpan.FromSeconds(60)))!;

        Assert.Equal([new MotionTrackPoint(5000, 0.1, 0.2, 0.3, 0.4)], points);
        Assert.Null(MotionTrack.Parse("{ kaputt"));
    }
}
