using System.IO;

namespace CctvTray.App.Streaming;

/// <summary>Findet das gebündelte ffmpeg unter <c>Tools\ffmpeg\ffmpeg.exe</c> neben der exe.</summary>
public static class FfmpegLocator
{
    /// <summary>Erwarteter Pfad zu <c>ffmpeg.exe</c>, unabhängig davon, ob die Datei existiert.</summary>
    public static string ExpectedPath { get; } = Path.Combine(AppContext.BaseDirectory, "Tools", "ffmpeg", "ffmpeg.exe");

    /// <summary>Liefert den Pfad zu <c>ffmpeg.exe</c> oder <c>null</c>, wenn ffmpeg fehlt (etwa im Debug-Build ohne Skriptlauf).</summary>
    /// <returns>Absoluter Pfad oder <c>null</c>.</returns>
    public static string? TryFind() => File.Exists(ExpectedPath) ? ExpectedPath : null;
}
