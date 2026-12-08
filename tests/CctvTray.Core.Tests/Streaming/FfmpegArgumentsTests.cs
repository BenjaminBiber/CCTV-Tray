using CctvTray.Core.Settings;
using CctvTray.Core.Streaming;

namespace CctvTray.Core.Tests.Streaming;

public sealed class FfmpegArgumentsTests
{
    private const string Dir = @"C:\Temp\CCTVTray-stream\abc";

    private static FfmpegStreamOptions Webcam(StreamQuality quality = StreamQuality.P720) =>
        new("h264_mf", quality, Dir) { VideoDevice = "HD Web Camera" };

    /// <summary>Wert direkt nach der ersten Option <paramref name="name"/>.</summary>
    private static string ValueOf(IReadOnlyList<string> args, string name)
    {
        var index = args.ToList().IndexOf(name);
        Assert.True(index >= 0, $"Option {name} fehlt");
        return args[index + 1];
    }

    [Theory]
    [InlineData(StreamQuality.P480, "854x480", "scale=-2:480,format=yuv420p,fps=15", "1000k", "2000k")]
    [InlineData(StreamQuality.P720, "1280x720", "scale=-2:720,format=yuv420p,fps=15", "2500k", "5000k")]
    [InlineData(StreamQuality.P1080, "1920x1080", "scale=-2:1080,format=yuv420p,fps=15", "4500k", "9000k")]
    public void Webcam_UsesQualityProfile(StreamQuality quality, string size, string filter, string bitrate, string bufsize)
    {
        var args = FfmpegArguments.Build(Webcam(quality));

        Assert.Equal(size, ValueOf(args, "-video_size"));
        Assert.Equal("15", ValueOf(args, "-framerate"));
        Assert.Equal(filter, ValueOf(args, "-vf"));
        Assert.Equal(bitrate, ValueOf(args, "-b:v"));
        Assert.Equal(bitrate, ValueOf(args, "-maxrate"));
        Assert.Equal(bufsize, ValueOf(args, "-bufsize"));
        Assert.Equal("30", ValueOf(args, "-g"));
        Assert.Equal("30", ValueOf(args, "-keyint_min"));
    }

    [Fact]
    public void Webcam_WithoutMicrophone_HasFullCommandLine()
    {
        var args = FfmpegArguments.Build(Webcam());

        Assert.Equal(
            [
                "-hide_banner", "-loglevel", "warning", "-nostats",
                "-f", "dshow", "-rtbufsize", "64M", "-video_size", "1280x720", "-framerate", "15", "-i", "video=HD Web Camera",
                "-vf", "scale=-2:720,format=yuv420p,fps=15",
                "-c:v", "h264_mf", "-b:v", "2500k", "-maxrate", "2500k", "-bufsize", "5000k", "-g", "30", "-keyint_min", "30",
                "-rate_control", "cbr", "-scenario", "live_streaming",
                "-an",
                "-f", "hls", "-hls_time", "2", "-hls_list_size", "6",
                "-hls_flags", "delete_segments+omit_endlist+independent_segments+temp_file",
                "-hls_segment_filename", Path.Combine(Dir, "seg_%05d.ts"), Path.Combine(Dir, "index.m3u8"),
            ],
            args);
    }

    [Fact]
    public void Webcam_WithMicrophone_CombinesInputAndEncodesAac()
    {
        var args = FfmpegArguments.Build(Webcam() with { AudioDevice = "Mikrofon (HD Web Camera)" });

        Assert.Equal("video=HD Web Camera:audio=Mikrofon (HD Web Camera)", ValueOf(args, "-i"));
        Assert.Equal("aac", ValueOf(args, "-c:a"));
        Assert.Equal("96k", ValueOf(args, "-b:a"));
        Assert.Equal("48000", ValueOf(args, "-ar"));
        Assert.DoesNotContain("-an", args);
        Assert.DoesNotContain("-map", args);
    }

    [Fact]
    public void Webcam_WithoutMicrophone_DisablesAudio()
    {
        var args = FfmpegArguments.Build(Webcam());

        Assert.Contains("-an", args);
        Assert.DoesNotContain("-c:a", args);
    }

    [Fact]
    public void Fallback_OmitsVideoSizeAndFramerate()
    {
        var args = FfmpegArguments.Build(Webcam() with { RequestDeviceFormat = false });

        Assert.DoesNotContain("-video_size", args);
        Assert.DoesNotContain("-framerate", args);
        Assert.Equal("video=HD Web Camera", ValueOf(args, "-i"));
        Assert.Equal("scale=-2:720,format=yuv420p,fps=15", ValueOf(args, "-vf"));
    }

    [Theory]
    [InlineData("Kamera \"Büro\" 2", "video=Kamera \"Büro\" 2")]
    [InlineData("Logitech Webcam C920 – Größe ä/ö/ü", "video=Logitech Webcam C920 – Größe ä/ö/ü")]
    [InlineData("Cam with 'single' quotes & spaces", "video=Cam with 'single' quotes & spaces")]
    public void DeviceName_IsPassedVerbatimAsOneElement(string device, string expected)
    {
        var args = FfmpegArguments.Build(Webcam() with { VideoDevice = device });

        Assert.Single(args, a => a == expected);
    }

    [Fact]
    public void Webcam_WithoutDevice_Throws()
    {
        Assert.Throws<ArgumentException>(() => FfmpegArguments.Build(new FfmpegStreamOptions("h264_mf", StreamQuality.P720, Dir)));
    }

    [Fact]
    public void TestSource_ReplacesDshowWithLavfi()
    {
        var args = FfmpegArguments.Build(new FfmpegStreamOptions("h264_qsv", StreamQuality.P720, Dir) { TestSource = true, VideoDevice = "egal" });

        Assert.DoesNotContain("dshow", args);
        Assert.DoesNotContain("-video_size", args);
        Assert.Equal(["-re", "-f", "lavfi", "-i", "testsrc2=size=1280x720:rate=15"], args.Skip(4).Take(5));
        Assert.Contains("-an", args);
        Assert.DoesNotContain("-map", args);
    }

    [Fact]
    public void TestSource_WithAudio_AddsSineAndMapsBothInputs()
    {
        var args = FfmpegArguments.Build(new FfmpegStreamOptions("h264_qsv", StreamQuality.P480, Dir) { TestSource = true, AudioDevice = "Mikrofon" });

        Assert.Equal(
            ["-re", "-f", "lavfi", "-i", "testsrc2=size=854x480:rate=15", "-re", "-f", "lavfi", "-i", "sine=frequency=440:sample_rate=48000"],
            args.Skip(4).Take(10));
        Assert.Equal(["-map", "0:v:0", "-map", "1:a:0"], args.SkipWhile(a => a != "-map").Take(4));
        Assert.Equal("aac", ValueOf(args, "-c:a"));
    }

    [Theory]
    [InlineData("h264_nvenc", new[] { "-preset", "p4", "-tune", "ll", "-bf", "0" })]
    [InlineData("h264_qsv", new[] { "-preset", "veryfast", "-bf", "0" })]
    [InlineData("h264_amf", new[] { "-usage", "lowlatency", "-bf", "0" })]
    [InlineData("h264_mf", new[] { "-rate_control", "cbr", "-scenario", "live_streaming" })]
    [InlineData("libopenh264", new[] { "-allow_skip_frames", "1" })]
    public void EncoderSpecificOptions_FollowKeyframeOptions(string encoder, string[] expected)
    {
        var args = FfmpegArguments.Build(Webcam() with { Encoder = encoder });

        var index = args.ToList().IndexOf("-keyint_min");
        Assert.Equal(expected, args.Skip(index + 2).Take(expected.Length));
        Assert.Equal(encoder, ValueOf(args, "-c:v"));
    }

    [Fact]
    public void EncoderProbe_RunsOneSecondTestSourceIntoNull()
    {
        var args = FfmpegArguments.BuildEncoderProbe("h264_qsv");

        Assert.Equal(
            [
                "-hide_banner", "-loglevel", "error",
                "-f", "lavfi", "-i", "testsrc2=size=320x240:rate=15", "-t", "1",
                "-vf", "format=yuv420p", "-c:v", "h264_qsv", "-preset", "veryfast", "-bf", "0",
                "-f", "null", "-",
            ],
            FfmpegArguments.BuildEncoderProbe("h264_qsv"));
        Assert.Equal(args, FfmpegArguments.BuildEncoderProbe("h264_qsv"));
    }

    [Fact]
    public void QualityProfiles_MatchPlan()
    {
        Assert.Equal(new StreamQualityProfile(854, 480, 1000), StreamQualityProfile.For(StreamQuality.P480));
        Assert.Equal(new StreamQualityProfile(1280, 720, 2500), StreamQualityProfile.For(StreamQuality.P720));
        Assert.Equal(new StreamQualityProfile(1920, 1080, 4500), StreamQualityProfile.For(StreamQuality.P1080));
        Assert.Equal(15, StreamQualityProfile.FramesPerSecond);
    }
}
