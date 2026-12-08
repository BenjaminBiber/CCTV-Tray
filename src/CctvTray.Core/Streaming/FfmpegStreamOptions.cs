using CctvTray.Core.Settings;

namespace CctvTray.Core.Streaming;

/// <summary>Eingaben für <see cref="FfmpegArguments.Build"/>.</summary>
/// <param name="Encoder">H.264-Encoder, z. B. <c>h264_mf</c> (siehe <see cref="EncoderSelector"/>).</param>
/// <param name="Quality">Qualitätsstufe.</param>
/// <param name="OutputDirectory">Arbeitsordner, in den Playlist und Segmente geschrieben werden.</param>
public sealed record FfmpegStreamOptions(string Encoder, StreamQuality Quality, string OutputDirectory)
{
    /// <summary>DirectShow-Name der Webcam; Pflicht, außer bei <see cref="TestSource"/>.</summary>
    public string? VideoDevice { get; init; }

    /// <summary>DirectShow-Name des Mikrofons; <c>null</c> = ohne Ton. Bei der Testquelle: Ton aus <c>sine</c>.</summary>
    public string? AudioDevice { get; init; }

    /// <summary>Testbild <c>testsrc2</c> statt der Webcam (Debug-Argument <c>--dev-stream-testsrc</c>).</summary>
    public bool TestSource { get; init; }

    /// <summary>
    /// <c>-video_size</c> und <c>-framerate</c> an DirectShow übergeben; <see langword="false"/> für den zweiten Versuch,
    /// wenn das Gerät die Wunschwerte nicht öffnet (die Skalierung übernimmt dann <c>-vf</c>).
    /// </summary>
    public bool RequestDeviceFormat { get; init; } = true;
}
