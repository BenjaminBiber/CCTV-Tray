using System.Globalization;
using CctvTray.Core.Snapshots;

namespace CctvTray.Core.Motion;

/// <summary>
/// Dateinamen beim Speichern aus der Vollbild-Ansicht (Taste S, specs/003 FR-213): Vorschlag
/// <c>&lt;Kamera&gt;_&lt;yyyy-MM-dd_HH-mm-ss&gt;</c>, daraus MP4 und JPEG mit gleichem Namensstamm.
/// </summary>
public static class ExportNames
{
    /// <summary>Vorgeschlagener Namensstamm ohne Endung.</summary>
    /// <param name="cameraName">Name der Kamera.</param>
    /// <param name="startLocal">Beginn des Ereignisses in Ortszeit.</param>
    /// <returns>Namensstamm.</returns>
    public static string SuggestStem(string cameraName, DateTime startLocal) =>
        $"{SnapshotFileName.Sanitize(cameraName)}_{startLocal.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture)}";

    /// <summary>Zielpfade zu dem im Speichern-Dialog gewählten Pfad; eine Endung dort wird ersetzt.</summary>
    /// <param name="chosenPath">Gewählter Pfad (mit oder ohne Endung).</param>
    /// <returns>Pfad des Videos (<c>.mp4</c>) und des Bilds (<c>.jpg</c>).</returns>
    public static (string Video, string Image) Targets(string chosenPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chosenPath);
        var extension = Path.GetExtension(chosenPath);
        var stem = extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase)
                   || extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                   || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)
            ? chosenPath[..^extension.Length]
            : chosenPath;
        return (stem + ".mp4", stem + ".jpg");
    }
}
