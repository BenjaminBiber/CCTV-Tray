using System.Net;

namespace CctvTray.Core.Streaming;

/// <summary>Einstellungen für einen <see cref="StreamHttpServer"/>.</summary>
/// <param name="Directory">HLS-Ordner der Sendung (<c>index.m3u8</c>, <c>seg_NNNNN.ts</c>).</param>
/// <param name="Token">Geheimes Token im Pfad <c>/live/&lt;token&gt;/</c>.</param>
/// <param name="Port">Port; <c>0</c> wählt einen freien Port (für Tests).</param>
/// <param name="BindAddresses">Adressen, an die gebunden wird (LAN-IPv4 und 127.0.0.1).</param>
public sealed record StreamHttpServerOptions(
    string Directory,
    string Token,
    int Port,
    IReadOnlyList<IPAddress> BindAddresses);
