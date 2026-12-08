using System.Globalization;
using System.Text;

namespace CctvTray.Core.Snapshots;

/// <summary>
/// Dateiname eines Snapshots: <c>&lt;Kameraname&gt;_&lt;yyyy-MM-dd_HH-mm-ss&gt;.png</c> (research.md › R11).
/// </summary>
public static class SnapshotFileName
{
    private const string Fallback = "Kamera";

    // Feste Liste statt Path.GetInvalidFileNameChars(), damit das Ergebnis auf jedem Betriebssystem gleich ist.
    private static readonly char[] Invalid = ['\\', '/', ':', '*', '?', '"', '<', '>', '|'];

    /// <summary>
    /// Bildet einen freien Dateinamen.
    /// </summary>
    /// <param name="cameraName">Anzeigename der Kamera.</param>
    /// <param name="taken">Ortszeit der Aufnahme.</param>
    /// <param name="exists">Prüft, ob ein Dateiname im Zielordner schon vergeben ist.</param>
    /// <returns>Dateiname ohne Ordner; bei Kollision mit Suffix <c>_2</c>, <c>_3</c> ….</returns>
    public static string Create(string cameraName, DateTime taken, Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(exists);
        var stem = $"{Sanitize(cameraName)}_{taken.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture)}";
        var name = stem + ".png";
        for (var suffix = 2; exists(name); suffix++)
        {
            name = $"{stem}_{suffix}.png";
        }

        return name;
    }

    /// <summary>
    /// Ersetzt in Dateinamen ungültige Zeichen und Steuerzeichen durch <c>_</c>.
    /// </summary>
    /// <param name="cameraName">Anzeigename der Kamera.</param>
    /// <returns>Bereinigter Name; leer oder nur Punkte ergibt <c>Kamera</c>.</returns>
    public static string Sanitize(string? cameraName)
    {
        var builder = new StringBuilder();
        foreach (var c in (cameraName ?? "").Trim())
        {
            builder.Append(char.IsControl(c) || Array.IndexOf(Invalid, c) >= 0 ? '_' : c);
        }

        var result = builder.ToString().Trim('.', ' ');
        return result.Length == 0 ? Fallback : result;
    }
}
