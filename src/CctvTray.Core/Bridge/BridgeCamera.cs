namespace CctvTray.Core.Bridge;

/// <summary>Eine Kamera, wie sie die Web-Oberfläche in <see cref="ConfigMessage"/> erhält.</summary>
/// <param name="Channel">Kanalnummer ab 1.</param>
/// <param name="Id">ID der Kamera.</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="StreamUrl">Original-URL der HLS-Playlist (nicht die Proxy-Adresse).</param>
public sealed record BridgeCamera(int Channel, Guid Id, string Name, string StreamUrl);
