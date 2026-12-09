using System.Globalization;

namespace CctvTray.Core.Motion;

/// <summary>
/// Liest HLS-Playlists (Master und Media) ohne Netzwerk; relative URIs werden gegen die
/// Playlist-Adresse aufgelöst (specs/003-bewegungserkennung/plan.md › Segment-Fetcher).
/// </summary>
public static class HlsPlaylistParser
{
    /// <summary>Liest eine Playlist.</summary>
    /// <param name="text">Inhalt der Playlist (LF oder CRLF).</param>
    /// <param name="baseUri">Adresse, unter der die Playlist geladen wurde.</param>
    /// <returns>Die Playlist oder <see langword="null"/>, wenn der Text nicht mit <c>#EXTM3U</c> beginnt.</returns>
    public static HlsPlaylist? Parse(string text, Uri baseUri)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(baseUri);

        var lines = text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        if (lines.Count == 0 || !lines[0].TrimStart('﻿').StartsWith("#EXTM3U", StringComparison.Ordinal))
        {
            return null;
        }

        var variants = new List<HlsVariant>();
        var segments = new List<HlsMediaSegment>();
        var targetDuration = TimeSpan.Zero;
        long mediaSequence = 0;
        var endList = false;
        long? pendingBandwidth = null;
        TimeSpan? pendingDuration = null;
        var pendingDiscontinuity = false;
        Uri? currentMap = null;

        foreach (var line in lines.Skip(1))
        {
            if (line.StartsWith('#'))
            {
                if (TryValue(line, "#EXT-X-STREAM-INF:", out var attributes))
                {
                    pendingBandwidth = ReadBandwidth(attributes);
                }
                else if (TryValue(line, "#EXTINF:", out var inf))
                {
                    var number = inf.Split(',')[0];
                    pendingDuration = double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
                        ? TimeSpan.FromSeconds(seconds)
                        : TimeSpan.Zero;
                }
                else if (TryValue(line, "#EXT-X-TARGETDURATION:", out var target)
                         && double.TryParse(target, NumberStyles.Float, CultureInfo.InvariantCulture, out var targetSeconds))
                {
                    targetDuration = TimeSpan.FromSeconds(targetSeconds);
                }
                else if (TryValue(line, "#EXT-X-MEDIA-SEQUENCE:", out var sequence)
                         && long.TryParse(sequence, NumberStyles.Integer, CultureInfo.InvariantCulture, out var first))
                {
                    mediaSequence = first;
                }
                else if (TryValue(line, "#EXT-X-MAP:", out var map))
                {
                    currentMap = ReadAttribute(map, "URI") is { } mapUri && Uri.TryCreate(baseUri, mapUri, out var resolved)
                        ? resolved
                        : null;
                }
                else if (line == "#EXT-X-DISCONTINUITY")
                {
                    pendingDiscontinuity = true;
                }
                else if (line == "#EXT-X-ENDLIST")
                {
                    endList = true;
                }

                continue;
            }

            if (!Uri.TryCreate(baseUri, line, out var uri))
            {
                pendingBandwidth = null;
                pendingDuration = null;
                continue;
            }

            if (pendingBandwidth is { } bandwidth)
            {
                variants.Add(new HlsVariant(uri, bandwidth));
                pendingBandwidth = null;
            }
            else if (pendingDuration is { } duration)
            {
                segments.Add(new HlsMediaSegment(mediaSequence + segments.Count, duration, uri, pendingDiscontinuity) { InitUri = currentMap });
                pendingDuration = null;
                pendingDiscontinuity = false;
            }
        }

        return new HlsPlaylist(variants, segments, targetDuration, mediaSequence, endList);
    }

    private static bool TryValue(string line, string tag, out string value)
    {
        if (line.StartsWith(tag, StringComparison.Ordinal))
        {
            value = line[tag.Length..].Trim();
            return true;
        }

        value = "";
        return false;
    }

    private static string? ReadAttribute(string attributes, string name)
    {
        foreach (var part in SplitAttributes(attributes))
        {
            var eq = part.IndexOf('=', StringComparison.Ordinal);
            if (eq > 0 && string.Equals(part[..eq].Trim(), name, StringComparison.OrdinalIgnoreCase))
            {
                return part[(eq + 1)..].Trim().Trim('"');
            }
        }

        return null;
    }

    private static long ReadBandwidth(string attributes)
    {
        foreach (var part in SplitAttributes(attributes))
        {
            var eq = part.IndexOf('=', StringComparison.Ordinal);
            if (eq > 0
                && string.Equals(part[..eq].Trim(), "BANDWIDTH", StringComparison.OrdinalIgnoreCase)
                && long.TryParse(part[(eq + 1)..].Trim().Trim('"'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var bandwidth))
            {
                return bandwidth;
            }
        }

        return 0;
    }

    private static IEnumerable<string> SplitAttributes(string attributes)
    {
        var start = 0;
        var quoted = false;
        for (var i = 0; i < attributes.Length; i++)
        {
            if (attributes[i] == '"')
            {
                quoted = !quoted;
            }
            else if (attributes[i] == ',' && !quoted)
            {
                yield return attributes[start..i];
                start = i + 1;
            }
        }

        yield return attributes[start..];
    }
}
