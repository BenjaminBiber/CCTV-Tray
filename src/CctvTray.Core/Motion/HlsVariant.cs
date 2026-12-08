namespace CctvTray.Core.Motion;

/// <summary>Eine Variante (<c>#EXT-X-STREAM-INF</c>) einer HLS-Master-Playlist.</summary>
/// <param name="Uri">Absolute Adresse der Media-Playlist.</param>
/// <param name="Bandwidth">Wert von <c>BANDWIDTH</c> in Bit/s; 0, wenn das Attribut fehlt.</param>
public sealed record HlsVariant(Uri Uri, long Bandwidth);
