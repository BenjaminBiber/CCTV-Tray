using System.Globalization;

namespace CctvTray.Core.Motion;

/// <summary>
/// ffmpeg-Argumentlisten der Bewegungserkennung (specs/003-bewegungserkennung/plan.md › Dekodierung, Ereignisbild).
/// Jedes Element ist genau ein Argument für <c>ProcessStartInfo.ArgumentList</c>.
/// </summary>
public static class MotionFfmpegArguments
{
    /// <summary>Analyse-Bildrate des Dekoders.</summary>
    public const int FramesPerSecond = 2;

    /// <summary>Breite des Vorschaubilds in Pixeln.</summary>
    public const int ThumbnailWidth = 320;

    /// <summary>JPEG-Qualität (<c>-q:v</c>, 2 = beste, 31 = schlechteste).</summary>
    public const int JpegQuality = 3;

    /// <summary>Abstand zweier Analyse-Frames.</summary>
    public static readonly TimeSpan FrameInterval = TimeSpan.FromSeconds(1.0 / FramesPerSecond);

    /// <summary>
    /// Langlaufender Dekoder: MPEG-TS bzw. fragmentiertes MP4 von stdin → 320×180 Grau mit 2 fps als Rohdaten auf stdout
    /// (je Frame <see cref="MotionDetector.FrameSize"/> Bytes). <c>-thread_type slice</c> statt Frame-Threading und
    /// kurzes Proben, weil ffmpeg sonst je ein Segment zurückhält (Verzögerung ≤ 3 s, specs/003 plan.md › Dekodierung).
    /// Dekodiert wird per Prozessor ohne <c>-hwaccel</c>: Hardware-Dekodierung belegte ~190 MB je Kamera (SC-203: ≤ 80 MB).
    /// </summary>
    /// <param name="fragmentedMp4">
    /// <c>true</c> für fragmentiertes MP4 (Init-Segment, dann Fragmente nach stdin), sonst MPEG-TS.
    /// </param>
    /// <returns>Argumentliste ohne Programmnamen.</returns>
    public static IReadOnlyList<string> Decoder(bool fragmentedMp4 = false) =>
    [
        "-hide_banner", "-loglevel", "error", "-nostats", "-thread_type", "slice",
        "-probesize", "100000", "-analyzeduration", "500000",
        "-f", Format(fragmentedMp4), "-i", "pipe:0", "-an",
        "-vf", $"fps={Number(FramesPerSecond)},scale={Number(MotionDetector.FrameWidth)}:{Number(MotionDetector.FrameHeight)}:flags=area,format=gray",
        "-f", "rawvideo", "pipe:1",
    ];

    /// <summary>
    /// Einzelbild aus einem Segment auf stdin: volle Auflösung als JPEG und optional ein Vorschaubild mit
    /// <see cref="ThumbnailWidth"/> px Breite. Rohbild ohne Effekte (FR-210).
    /// </summary>
    /// <param name="offset">Stelle im Segment ab dessen Beginn; negative Werte gelten als 0.</param>
    /// <param name="imagePath">Zieldatei des Bilds in voller Auflösung.</param>
    /// <param name="thumbnailPath">Zieldatei des Vorschaubilds oder <c>null</c>.</param>
    /// <param name="fragmentedMp4"><c>true</c>, wenn stdin Init-Segment und MP4-Fragment enthält, sonst MPEG-TS.</param>
    /// <returns>Argumentliste ohne Programmnamen.</returns>
    public static IReadOnlyList<string> Grab(TimeSpan offset, string imagePath, string? thumbnailPath, bool fragmentedMp4 = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(imagePath);
        var seek = Math.Max(0, offset.TotalSeconds).ToString("0.000", CultureInfo.InvariantCulture);
        var quality = Number(JpegQuality);
        var args = new List<string>
        {
            "-hide_banner", "-loglevel", "error", "-nostats", "-f", Format(fragmentedMp4), "-i", "pipe:0",
            "-map", "0:v:0", "-ss", seek, "-frames:v", "1", "-q:v", quality, "-y", imagePath,
        };
        if (!string.IsNullOrEmpty(thumbnailPath))
        {
            args.AddRange(["-map", "0:v:0", "-ss", seek, "-vf", $"scale={Number(ThumbnailWidth)}:-2",
                "-frames:v", "1", "-q:v", quality, "-y", thumbnailPath]);
        }

        return args;
    }

    /// <summary>
    /// Remux eines Clips ohne Neukodierung: Segmente (bei fMP4 mit vorangestelltem Init-Segment) von stdin → MP4 ohne
    /// Ton mit <c>moov</c> am Anfang (<c>-c copy -an -movflags +faststart</c>), damit auch der Windows Media Player
    /// sie abspielt. Das Format ist fest <c>mp4</c>, damit die Zieldatei eine Zwischenendung tragen darf.
    /// </summary>
    /// <param name="clipPath">Zieldatei.</param>
    /// <param name="fragmentedMp4"><c>true</c>, wenn stdin Init-Segment und MP4-Fragmente enthält, sonst MPEG-TS.</param>
    /// <returns>Argumentliste ohne Programmnamen.</returns>
    public static IReadOnlyList<string> Remux(string clipPath, bool fragmentedMp4 = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(clipPath);
        return
        [
            "-hide_banner", "-loglevel", "error", "-nostats", "-f", Format(fragmentedMp4), "-i", "pipe:0",
            "-map", "0:v:0", "-c", "copy", "-an", "-movflags", "+faststart", "-f", "mp4", "-y", clipPath,
        ];
    }

    private static string Format(bool fragmentedMp4) => fragmentedMp4 ? "mp4" : "mpegts";

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
