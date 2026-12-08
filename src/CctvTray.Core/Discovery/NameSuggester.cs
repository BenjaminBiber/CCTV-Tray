using System.Globalization;
using CctvTray.Core.Settings;

namespace CctvTray.Core.Discovery;

/// <summary>
/// Schlägt Namen für erkannte Streams vor (research.md › R8): das Pfadsegment vor der Datei, wenn es nicht
/// generisch ist (<c>cam1</c> → „Cam1“), sonst Seitentitel plus laufende Nummer bzw. „Kamera n“.
/// Jeder Vorschlag ist ein gültiger Name nach data-model.md › Camera.name.
/// </summary>
public static class NameSuggester
{
    /// <summary>Name, wenn die Seite keinen Titel hat.</summary>
    public const string FallbackName = "Kamera";

    private static readonly HashSet<string> GenericSegments = new(StringComparer.OrdinalIgnoreCase)
    {
        "hls", "live", "stream", "streams", "video", "videos", "media", "playlist", "playlists", "index",
        "master", "play", "out", "chunklist", "abr", "cmaf", "m3u8",
    };

    /// <summary>
    /// Name aus dem Pfadsegment vor der Datei.
    /// </summary>
    /// <param name="streamUrl">Adresse der Playlist.</param>
    /// <returns>Der Name oder <c>null</c>, wenn das Segment fehlt, generisch oder nur eine Zahl ist.</returns>
    public static string? FromPath(Uri streamUrl)
    {
        ArgumentNullException.ThrowIfNull(streamUrl);
        var segments = streamUrl.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2)
        {
            return null;
        }

        var segment = Collapse(Uri.UnescapeDataString(segments[^2]));
        if (segment.Length == 0 || GenericSegments.Contains(segment) || segment.All(char.IsAsciiDigit))
        {
            return null;
        }

        var name = char.ToUpper(segment[0], CultureInfo.InvariantCulture) + segment[1..];
        return Shorten(name, CameraList.MaxNameLength);
    }

    /// <summary>
    /// Vorschläge für alle Streams; Streams ohne Namen aus dem Pfad werden mit dem Seitentitel durchnummeriert.
    /// </summary>
    /// <param name="streamUrls">Adressen in Reihenfolge der Ergebnisliste.</param>
    /// <param name="pageTitle">Titel der Seite, falls bekannt.</param>
    /// <returns>Je Adresse ein Name mit 1–40 Zeichen.</returns>
    public static IReadOnlyList<string> SuggestAll(IReadOnlyList<Uri> streamUrls, string? pageTitle)
    {
        ArgumentNullException.ThrowIfNull(streamUrls);
        var title = Collapse(pageTitle ?? "");
        if (title.Length == 0)
        {
            title = FallbackName;
        }

        var number = 0;
        return streamUrls
            .Select(url => FromPath(url) ?? Numbered(title, ++number))
            .ToList();
    }

    private static string Numbered(string title, int number)
    {
        var suffix = " " + number.ToString(CultureInfo.InvariantCulture);
        return Shorten(title, CameraList.MaxNameLength - suffix.Length) + suffix;
    }

    private static string Shorten(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength].TrimEnd();

    private static string Collapse(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
