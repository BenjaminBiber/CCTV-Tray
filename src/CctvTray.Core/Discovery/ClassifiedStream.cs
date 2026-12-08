namespace CctvTray.Core.Discovery;

/// <summary>Ein nach der Deduplizierung verbliebener Stream (research.md › R8).</summary>
/// <param name="StreamUrl">Adresse der Playlist, wie sie geladen wurde.</param>
/// <param name="IsMaster">Ob die Playlist eine Master-Playlist mit <c>#EXT-X-STREAM-INF</c> ist.</param>
public sealed record ClassifiedStream(Uri StreamUrl, bool IsMaster);
