using System.Globalization;

namespace CctvTray.Core.Streaming;

/// <summary>
/// Baut die ffmpeg-Argumentlisten für <c>ProcessStartInfo.ArgumentList</c> (specs/002-eigener-stream/plan.md › ffmpeg-Aufruf).
/// Jedes Element ist genau ein Argument; Gerätenamen werden nicht maskiert, das übernimmt <c>ArgumentList</c>.
/// </summary>
public static class FfmpegArguments
{
    /// <summary>Dateiname der HLS-Playlist im Arbeitsordner.</summary>
    public const string PlaylistName = StreamUrlBuilder.PlaylistName;

    /// <summary>Muster der Segmentdateien (passt zur Route <c>seg_\d{5}\.ts</c> des Servers).</summary>
    public const string SegmentPattern = "seg_%05d.ts";

    private const int KeyframeInterval = 2 * StreamQualityProfile.FramesPerSecond;

    /// <summary>Argumente für die Sendung: Webcam bzw. Testquelle → H.264 → rollierende HLS-Playlist.</summary>
    /// <param name="options">Encoder, Qualität, Quelle und Arbeitsordner.</param>
    /// <returns>Die Argumentliste ohne den Programmnamen.</returns>
    /// <exception cref="ArgumentException">Ohne Testquelle fehlt der Gerätename.</exception>
    public static IReadOnlyList<string> Build(FfmpegStreamOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(options.Encoder);
        ArgumentException.ThrowIfNullOrEmpty(options.OutputDirectory);
        if (!options.TestSource && string.IsNullOrEmpty(options.VideoDevice))
        {
            throw new ArgumentException("Ohne Testquelle ist ein Videogerät nötig.", nameof(options));
        }

        var profile = StreamQualityProfile.For(options.Quality);
        var fps = Number(StreamQualityProfile.FramesPerSecond);
        var size = $"{Number(profile.Width)}x{Number(profile.Height)}";
        var withAudio = !string.IsNullOrEmpty(options.AudioDevice);
        // -nostats: keine Fortschrittszeilen auf stderr, das Log bekommt nur Warnungen und Fehler.
        var args = new List<string> { "-hide_banner", "-loglevel", "warning", "-nostats" };

        if (options.TestSource)
        {
            args.AddRange(["-re", "-f", "lavfi", "-i", $"testsrc2=size={size}:rate={fps}"]);
            if (withAudio)
            {
                args.AddRange(["-re", "-f", "lavfi", "-i", "sine=frequency=440:sample_rate=48000"]);
            }
        }
        else
        {
            args.AddRange(["-f", "dshow", "-rtbufsize", "64M"]);
            if (options.RequestDeviceFormat)
            {
                args.AddRange(["-video_size", size, "-framerate", fps]);
            }

            var input = "video=" + options.VideoDevice;
            if (withAudio)
            {
                input += ":audio=" + options.AudioDevice;
            }

            args.AddRange(["-i", input]);
        }

        args.AddRange(["-vf", $"scale=-2:{Number(profile.Height)},format=yuv420p,fps={fps}"]);
        if (options.TestSource && withAudio)
        {
            args.AddRange(["-map", "0:v:0", "-map", "1:a:0"]);
        }

        var bitrate = Number(profile.BitrateKbps) + "k";
        args.AddRange(
        [
            "-c:v", options.Encoder, "-b:v", bitrate, "-maxrate", bitrate, "-bufsize", Number(profile.BitrateKbps * 2) + "k",
            "-g", Number(KeyframeInterval), "-keyint_min", Number(KeyframeInterval),
        ]);
        args.AddRange(EncoderOptions(options.Encoder));
        args.AddRange(withAudio ? ["-c:a", "aac", "-b:a", "96k", "-ar", "48000"] : ["-an"]);
        args.AddRange(
        [
            "-f", "hls", "-hls_time", "2", "-hls_list_size", "6",
            "-hls_flags", "delete_segments+omit_endlist+independent_segments+temp_file",
            "-hls_segment_filename", Path.Combine(options.OutputDirectory, SegmentPattern),
            Path.Combine(options.OutputDirectory, PlaylistName),
        ]);
        return args;
    }

    /// <summary>Argumente der 1-s-Probe, ob ein Encoder auf diesem Rechner tatsächlich läuft.</summary>
    /// <param name="encoder">Encoder-Name.</param>
    /// <returns>Die Argumentliste ohne den Programmnamen.</returns>
    public static IReadOnlyList<string> BuildEncoderProbe(string encoder)
    {
        ArgumentException.ThrowIfNullOrEmpty(encoder);
        var args = new List<string>
        {
            "-hide_banner", "-loglevel", "error",
            "-f", "lavfi", "-i", "testsrc2=size=320x240:rate=15", "-t", "1",
            "-vf", "format=yuv420p", "-c:v", encoder,
        };
        args.AddRange(EncoderOptions(encoder));
        args.AddRange(["-f", "null", "-"]);
        return args;
    }

    /// <summary>Encoderspezifische Optionen: keine B-Frames und Low-Latency-Voreinstellungen.</summary>
    private static string[] EncoderOptions(string encoder) => encoder switch
    {
        "h264_nvenc" => ["-preset", "p4", "-tune", "ll", "-bf", "0"],
        "h264_qsv" => ["-preset", "veryfast", "-bf", "0"],
        "h264_amf" => ["-usage", "lowlatency", "-bf", "0"],
        "h264_mf" => ["-rate_control", "cbr", "-scenario", "live_streaming"],
        "libopenh264" => ["-allow_skip_frames", "1"],
        _ => [],
    };

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
