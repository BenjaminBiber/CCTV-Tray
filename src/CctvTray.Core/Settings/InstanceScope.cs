using System.Security.Cryptography;
using System.Text;

namespace CctvTray.Core.Settings;

/// <summary>
/// Bereich der Einzelinstanz-Sperre: ohne <c>CCTVTRAY_HOME</c> gilt eine Sperre je Windows-Sitzung,
/// mit gesetztem <c>CCTVTRAY_HOME</c> je Ordner, damit zwei Instanzen mit getrennter Konfiguration parallel laufen.
/// </summary>
public static class InstanceScope
{
    /// <summary>Liefert den Zusatz für Mutex- und Pipe-Namen.</summary>
    /// <param name="home">Wert von <c>CCTVTRAY_HOME</c> oder <c>null</c>.</param>
    /// <returns>Leer ohne Home, sonst <c>-</c> plus 16 Hex-Zeichen aus dem normalisierten Pfad.</returns>
    public static string Suffix(string? home)
    {
        if (string.IsNullOrWhiteSpace(home))
        {
            return "";
        }

        var normalized = Path.GetFullPath(home).TrimEnd('\\', '/').ToUpperInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return "-" + Convert.ToHexString(hash, 0, 8);
    }
}
