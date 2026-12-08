using System.Net;

namespace CctvTray.Core.Streaming;

/// <summary>Baut den Link, unter dem andere Rechner im LAN die eigene Sendung abrufen.</summary>
public static class StreamUrlBuilder
{
    /// <summary>Name der Playlist im Sendeordner.</summary>
    public const string PlaylistName = "index.m3u8";

    /// <summary>Baut <c>http://&lt;adresse&gt;:&lt;port&gt;/live/&lt;token&gt;/index.m3u8</c>.</summary>
    /// <param name="address">LAN-Adresse des Senders.</param>
    /// <param name="port">Port des Stream-Servers.</param>
    /// <param name="token">Geheimes Token.</param>
    /// <returns>Die vollständige Playlist-URL.</returns>
    public static Uri Build(IPAddress address, int port, string token)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentException.ThrowIfNullOrEmpty(token);
        ArgumentOutOfRangeException.ThrowIfLessThan(port, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, 65535);

        var builder = new UriBuilder(Uri.UriSchemeHttp, address.ToString(), port, $"/live/{token}/{PlaylistName}");
        return builder.Uri;
    }
}
