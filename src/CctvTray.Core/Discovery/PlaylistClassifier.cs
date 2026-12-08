namespace CctvTray.Core.Discovery;

/// <summary>
/// Unterscheidet Master- und Media-Playlists und dedupliziert die bei der Erkennung gefundenen Playlists:
/// Varianten einer Master-Playlist fallen weg, gleiche Adressen (nach <see cref="UrlNormalizer"/>) zählen einmal
/// (research.md › R8).
/// </summary>
public static class PlaylistClassifier
{
    private const string StreamInfTag = "#EXT-X-STREAM-INF";
    private const string MediaTag = "#EXT-X-MEDIA:";

    private static readonly string[] PlaylistContentTypes =
        ["application/vnd.apple.mpegurl", "application/x-mpegurl", "audio/mpegurl", "audio/x-mpegurl"];

    /// <summary>Ob eine mitgeschnittene Anfrage nach einer Playlist aussieht (http/https, Pfad endet auf <c>.m3u8</c>).</summary>
    /// <param name="url">Adresse der Anfrage.</param>
    public static bool IsPlaylistRequest(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        return url.IsAbsoluteUri
               && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps)
               && url.AbsolutePath.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Ob ein <c>Content-Type</c> eine HLS-Playlist kennzeichnet.</summary>
    /// <param name="contentType">Wert des Headers, auch mit Parametern wie <c>charset</c>.</param>
    public static bool IsPlaylistContentType(string? contentType)
    {
        var mediaType = contentType?.Split(';', 2)[0].Trim() ?? "";
        return PlaylistContentTypes.Contains(mediaType, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Ob der Inhalt eine HLS-Playlist ist (beginnt mit <c>#EXTM3U</c>).</summary>
    /// <param name="content">Inhalt der Antwort.</param>
    public static bool IsPlaylist(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return content.TrimStart('﻿', ' ', '\t', '\r', '\n').StartsWith("#EXTM3U", StringComparison.Ordinal);
    }

    /// <summary>Ob die Playlist eine Master-Playlist ist (enthält <c>#EXT-X-STREAM-INF</c>).</summary>
    /// <param name="content">Inhalt der Playlist.</param>
    public static bool IsMaster(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return Lines(content).Any(line => line.StartsWith(StreamInfTag, StringComparison.Ordinal));
    }

    /// <summary>
    /// Adressen der Varianten und alternativen Spuren (<c>#EXT-X-MEDIA</c> mit <c>URI</c>) einer Master-Playlist,
    /// aufgelöst gegen die Adresse der Playlist.
    /// </summary>
    /// <param name="playlistUrl">Adresse der Master-Playlist.</param>
    /// <param name="content">Inhalt der Master-Playlist.</param>
    /// <returns>Absolute Adressen in Reihenfolge des Auftretens.</returns>
    public static IReadOnlyList<Uri> Variants(Uri playlistUrl, string content)
    {
        ArgumentNullException.ThrowIfNull(playlistUrl);
        ArgumentNullException.ThrowIfNull(content);
        var variants = new List<Uri>();
        var expectVariant = false;
        foreach (var line in Lines(content))
        {
            if (line.StartsWith(StreamInfTag, StringComparison.Ordinal))
            {
                expectVariant = true;
            }
            else if (line.StartsWith(MediaTag, StringComparison.Ordinal))
            {
                if (UriAttribute(line) is { } uri)
                {
                    Add(variants, playlistUrl, uri);
                }
            }
            else if (expectVariant && !line.StartsWith('#'))
            {
                Add(variants, playlistUrl, line);
                expectVariant = false;
            }
        }

        return variants;
    }

    /// <summary>
    /// Verwirft Antworten ohne Playlist, entfernt die Varianten aller Master-Playlists und behält von gleichen
    /// Adressen die zuerst gefundene.
    /// </summary>
    /// <param name="captured">Geladene Playlists in Reihenfolge des Mitschnitts.</param>
    /// <returns>Die verbliebenen Streams in Reihenfolge des Mitschnitts.</returns>
    public static IReadOnlyList<ClassifiedStream> Classify(IEnumerable<CapturedPlaylist> captured)
    {
        ArgumentNullException.ThrowIfNull(captured);
        var playlists = captured.Where(playlist => IsPlaylist(playlist.Content)).ToList();
        var variants = playlists
            .Where(playlist => IsMaster(playlist.Content))
            .SelectMany(playlist => Variants(playlist.Url, playlist.Content))
            .Select(UrlNormalizer.Normalize)
            .ToHashSet(StringComparer.Ordinal);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var streams = new List<ClassifiedStream>();
        foreach (var playlist in playlists)
        {
            var key = UrlNormalizer.Normalize(playlist.Url);
            if (!variants.Contains(key) && seen.Add(key))
            {
                streams.Add(new ClassifiedStream(playlist.Url, IsMaster(playlist.Content)));
            }
        }

        return streams;
    }

    private static IEnumerable<string> Lines(string content) =>
        content.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0);

    private static string? UriAttribute(string line)
    {
        const string marker = "URI=\"";
        var start = line.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0)
        {
            return null;
        }

        start += marker.Length;
        var end = line.IndexOf('"', start);
        return end > start ? line[start..end] : null;
    }

    private static void Add(List<Uri> variants, Uri playlistUrl, string reference)
    {
        if (Uri.TryCreate(playlistUrl, reference, out var resolved)
            && (resolved.Scheme == Uri.UriSchemeHttp || resolved.Scheme == Uri.UriSchemeHttps))
        {
            variants.Add(resolved);
        }
    }
}
