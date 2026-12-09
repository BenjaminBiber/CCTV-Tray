using CctvTray.Core.Motion;

namespace CctvTray.Core.Tests.Motion;

public class MotionFfmpegArgumentsTests
{
    [Fact]
    public void Decoder_MatchesPlan()
    {
        var args = MotionFfmpegArguments.Decoder();

        Assert.Equal(
            ["-hide_banner", "-loglevel", "error", "-nostats", "-thread_type", "slice",
             "-probesize", "100000", "-analyzeduration", "500000", "-f", "mpegts", "-i", "pipe:0", "-an",
             "-vf", "fps=2,scale=320:180:flags=area,format=gray", "-f", "rawvideo", "pipe:1"],
            args);
    }

    [Fact]
    public void FragmentedMp4_ReadsMp4FromStdin()
    {
        var decoder = MotionFfmpegArguments.Decoder(fragmentedMp4: true).ToList();
        var grab = MotionFfmpegArguments.Grab(TimeSpan.Zero, "full.jpg", null, fragmentedMp4: true).ToList();

        Assert.Equal("mp4", decoder[decoder.IndexOf("-f") + 1]);
        Assert.Equal("mp4", grab[grab.IndexOf("-f") + 1]);
    }

    [Fact]
    public void Decoder_FrameSizeMatchesDetector()
    {
        Assert.Equal(57_600, MotionDetector.FrameSize);
        Assert.Equal(TimeSpan.FromMilliseconds(500), MotionFfmpegArguments.FrameInterval);
    }

    [Fact]
    public void Grab_WritesFullAndThumbnailAtOffset()
    {
        var args = MotionFfmpegArguments.Grab(TimeSpan.FromMilliseconds(1500), @"C:\x\full.jpg", @"C:\x\thumb.jpg");

        Assert.Equal(
            ["-hide_banner", "-loglevel", "error", "-nostats", "-f", "mpegts", "-i", "pipe:0",
             "-map", "0:v:0", "-ss", "1.500", "-frames:v", "1", "-q:v", "3", "-y", @"C:\x\full.jpg",
             "-map", "0:v:0", "-ss", "1.500", "-vf", "scale=320:-2", "-frames:v", "1", "-q:v", "3", "-y", @"C:\x\thumb.jpg"],
            args);
    }

    [Fact]
    public void Grab_WithoutThumbnail_HasOneOutput()
    {
        var args = MotionFfmpegArguments.Grab(TimeSpan.Zero, "full.jpg", null);

        Assert.Single(args, a => a == "-frames:v");
        Assert.Equal("full.jpg", args[^1]);
    }

    [Fact]
    public void Remux_CopiesVideoWithoutAudio_WithFaststart()
    {
        Assert.Equal(
            ["-hide_banner", "-loglevel", "error", "-nostats", "-f", "mpegts", "-i", "pipe:0",
             "-map", "0:v:0", "-c", "copy", "-an", "-movflags", "+faststart", "-f", "mp4", "-y", @"C:\x\clip.mp4.part"],
            MotionFfmpegArguments.Remux(@"C:\x\clip.mp4.part"));
        Assert.Equal("mp4", MotionFfmpegArguments.Remux("clip.mp4", fragmentedMp4: true)[5]);
    }

    [Fact]
    public void Grab_NegativeOffset_IsClampedToZero()
    {
        var args = MotionFfmpegArguments.Grab(TimeSpan.FromSeconds(-2), "full.jpg", null);

        Assert.Equal("0.000", args[args.ToList().IndexOf("-ss") + 1]);
    }
}
