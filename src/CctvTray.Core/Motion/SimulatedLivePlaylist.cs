using System.Globalization;
using System.Text;

namespace CctvTray.Core.Motion;

/// <summary>
/// Macht aus einer abgeschlossenen HLS-Playlist (VOD) eine Live-Playlist, als liefe der Clip seit <c>elapsed</c>:
/// Ein Segment erscheint, sobald seine Laufzeit vorbei ist; sichtbar ist ein gleitendes Fenster ohne
/// <c>EXT-X-ENDLIST</c>. Nach dem Clipende bleibt die Playlist stehen. Für den Prüfserver <c>--dev-serve-folder</c>.
/// </summary>
public static class SimulatedLivePlaylist
{
    /// <summary>Anzahl der Segmente im Fenster.</summary>
    public const int Window = 6;

    /// <summary>Baut die Live-Playlist.</summary>
    /// <param name="vod">Geparste VOD-Playlist (Segment-URIs absolut).</param>
    /// <param name="elapsed">Zeit seit dem ersten Abruf.</param>
    /// <param name="loop">Clip endlos wiederholen (mit <c>EXT-X-DISCONTINUITY</c> an jedem Neuanfang) statt nach
    /// dem Clipende stehen zu bleiben; für Dauertests.</param>
    /// <returns>Text der Live-Playlist.</returns>
    public static string Build(HlsPlaylist vod, TimeSpan elapsed, bool loop = false)
    {
        ArgumentNullException.ThrowIfNull(vod);
        var count = vod.Segments.Count;
        var cycle = vod.Segments.Aggregate(TimeSpan.Zero, (sum, s) => sum + s.Duration);
        var cycles = 0L;
        if (loop && count > 0 && cycle > TimeSpan.Zero)
        {
            cycles = elapsed.Ticks / cycle.Ticks;
            elapsed -= TimeSpan.FromTicks(cycles * cycle.Ticks);
        }

        long available = cycles * count;
        var end = TimeSpan.Zero;
        foreach (var segment in vod.Segments)
        {
            end += segment.Duration;
            if (end > elapsed)
            {
                break;
            }

            available++;
        }

        var first = Math.Max(0, available - Window);
        var target = vod.TargetDuration > TimeSpan.Zero
            ? vod.TargetDuration
            : vod.Segments.Select(s => s.Duration).DefaultIfEmpty(TimeSpan.FromSeconds(2)).Max();
        var builder = new StringBuilder();
        builder.Append("#EXTM3U\n#EXT-X-VERSION:3\n");
        builder.Append(CultureInfo.InvariantCulture, $"#EXT-X-TARGETDURATION:{(int)Math.Ceiling(target.TotalSeconds)}\n");
        builder.Append(CultureInfo.InvariantCulture, $"#EXT-X-MEDIA-SEQUENCE:{first}\n");
        Uri? map = null;
        for (var i = first; i < available; i++)
        {
            var segment = vod.Segments[(int)(i % count)];
            if (i > first && i % count == 0)
            {
                builder.Append("#EXT-X-DISCONTINUITY\n");
            }

            if (segment.InitUri is { } init && init != map)
            {
                map = init;
                builder.Append("#EXT-X-MAP:URI=\"").Append(init.AbsoluteUri).Append("\"\n");
            }

            builder.Append(CultureInfo.InvariantCulture, $"#EXTINF:{segment.Duration.TotalSeconds:0.000},\n");
            builder.Append(segment.Uri.AbsoluteUri).Append('\n');
        }

        return builder.ToString();
    }
}
