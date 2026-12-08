namespace CctvTray.Core.Discovery;

/// <summary>Ergebnis eines Erkennungslaufs (research.md › R8).</summary>
/// <param name="PageUrl">Untersuchte Seite.</param>
/// <param name="PageTitle">Titel der Seite, falls geladen.</param>
/// <param name="Results">Gefundene Streams; leer, wenn nichts gefunden wurde.</param>
/// <param name="Error">Fehlermeldung, wenn die Seite nicht geladen werden konnte; sonst <c>null</c>.</param>
/// <param name="CapturedRequests">Zahl der mitgeschnittenen Playlist-Adressen (Diagnose).</param>
/// <param name="Duration">Dauer des Laufs.</param>
public sealed record DiscoveryOutcome(
    Uri PageUrl,
    string? PageTitle,
    IReadOnlyList<DiscoveryResult> Results,
    string? Error,
    int CapturedRequests,
    TimeSpan Duration);
