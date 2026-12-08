using CctvTray.Core.Bridge;

namespace CctvTray.Core.Settings;

/// <summary>
/// Regeln der Kameraverwaltung ohne Oberfläche: Kanalnummern, Sortieren und Prüfen einzelner Einträge
/// (data-model.md › Camera, FR-030).
/// </summary>
public static class CameraList
{
    /// <summary>Höchstlänge des Namens.</summary>
    public const int MaxNameLength = 40;

    /// <summary>
    /// Kanal jeder Kamera: Position unter den aktivierten in Listenreihenfolge, <c>null</c> für deaktivierte.
    /// </summary>
    /// <param name="cameras">Kameras in Listenreihenfolge.</param>
    /// <returns>Je Kamera der Kanal oder <c>null</c>.</returns>
    public static IReadOnlyList<int?> Channels(IReadOnlyList<Camera> cameras)
    {
        ArgumentNullException.ThrowIfNull(cameras);
        var channel = 0;
        return cameras.Select(camera => camera.Enabled ? ++channel : (int?)null).ToList();
    }

    /// <summary>Ob mehr Kameras aktiviert sind, als das Raster zeigt (mehr als 9).</summary>
    /// <param name="cameras">Kameras.</param>
    public static bool ExceedsGrid(IReadOnlyList<Camera> cameras)
    {
        ArgumentNullException.ThrowIfNull(cameras);
        return cameras.Count(camera => camera.Enabled) > ConfigMessageFactory.MaxCameras;
    }

    /// <summary>
    /// Verschiebt einen Eintrag um eine Position.
    /// </summary>
    /// <param name="cameras">Kameras.</param>
    /// <param name="index">Position des Eintrags.</param>
    /// <param name="offset"><c>-1</c> nach oben, <c>+1</c> nach unten.</param>
    /// <returns>Neue Liste; unverändert, wenn der Eintrag schon am Rand steht.</returns>
    public static IReadOnlyList<Camera> Move(IReadOnlyList<Camera> cameras, int index, int offset)
    {
        ArgumentNullException.ThrowIfNull(cameras);
        var target = index + offset;
        var list = cameras.ToList();
        if (index < 0 || index >= list.Count || target < 0 || target >= list.Count)
        {
            return list;
        }

        (list[index], list[target]) = (list[target], list[index]);
        return list;
    }

    /// <summary>
    /// Prüft Name und Stream-URL eines Eintrags gegen die übrigen Kameras.
    /// </summary>
    /// <param name="name">Anzeigename.</param>
    /// <param name="streamUrl">Stream-URL.</param>
    /// <param name="others">Die anderen Kameras (ohne den bearbeiteten Eintrag).</param>
    /// <returns>Fehlermeldungen; leer, wenn gültig.</returns>
    public static IReadOnlyList<string> ValidateEntry(string? name, string? streamUrl, IEnumerable<Camera> others)
    {
        ArgumentNullException.ThrowIfNull(others);
        var errors = new List<string>();
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length is < 1 or > MaxNameLength)
        {
            errors.Add($"Der Name muss 1–{MaxNameLength} Zeichen lang sein.");
        }

        if (!TryParseStreamUrl(streamUrl, out var uri))
        {
            errors.Add("Die Stream-URL muss eine absolute http- oder https-Adresse sein.");
        }
        else
        {
            var normalized = Discovery.UrlNormalizer.Normalize(uri);
            if (others.Any(camera => TryParseStreamUrl(camera.StreamUrl, out var other)
                                     && Discovery.UrlNormalizer.Normalize(other) == normalized))
            {
                errors.Add("Diese Stream-URL ist bereits konfiguriert.");
            }
        }

        return errors;
    }

    /// <summary>Liest eine absolute http/https-URL.</summary>
    /// <param name="value">Eingabe.</param>
    /// <param name="uri">Die URL, wenn gültig.</param>
    /// <returns><c>true</c>, wenn gültig.</returns>
    public static bool TryParseStreamUrl(string? value, out Uri uri)
    {
        if (Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var parsed)
            && (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps))
        {
            uri = parsed;
            return true;
        }

        uri = null!;
        return false;
    }
}
