using CctvTray.Core.Settings;

namespace CctvTray.Core.Streaming;

/// <summary>Bildgröße und Videobitrate einer <see cref="StreamQuality"/> (specs/002-eigener-stream/plan.md › ffmpeg-Aufruf).</summary>
/// <param name="Width">Breite in Pixeln.</param>
/// <param name="Height">Höhe in Pixeln.</param>
/// <param name="BitrateKbps">Videobitrate in kbit/s.</param>
public sealed record StreamQualityProfile(int Width, int Height, int BitrateKbps)
{
    /// <summary>Bildrate aller Profile.</summary>
    public const int FramesPerSecond = 15;

    /// <summary>Liefert das Profil zu einer Qualitätsstufe.</summary>
    /// <param name="quality">Qualitätsstufe aus den Settings.</param>
    /// <returns>Größe und Bitrate.</returns>
    public static StreamQualityProfile For(StreamQuality quality) => quality switch
    {
        StreamQuality.P480 => new StreamQualityProfile(854, 480, 1000),
        StreamQuality.P720 => new StreamQualityProfile(1280, 720, 2500),
        StreamQuality.P1080 => new StreamQualityProfile(1920, 1080, 4500),
        _ => throw new ArgumentOutOfRangeException(nameof(quality), quality, "Unbekannte Qualität."),
    };
}
