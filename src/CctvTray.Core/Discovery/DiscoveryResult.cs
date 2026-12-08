namespace CctvTray.Core.Discovery;

/// <summary>Ein erkannter Stream zur Auswahl im Dialog (data-model.md › 6.5 DiscoveryResult).</summary>
/// <param name="StreamUrl">Normalisierte Adresse der (Master-)Playlist.</param>
/// <param name="SuggestedName">Namensvorschlag nach <see cref="NameSuggester"/>.</param>
/// <param name="IsMaster">Ob die Playlist eine Master-Playlist ist (Diagnose).</param>
/// <param name="AlreadyConfigured">Ob eine vorhandene Kamera denselben Stream zeigt (FR-033).</param>
public sealed record DiscoveryResult(string StreamUrl, string SuggestedName, bool IsMaster, bool AlreadyConfigured)
{
    /// <summary>Auswahl im Dialog; Standard: nicht schon eingerichtet.</summary>
    public bool Selected { get; init; } = !AlreadyConfigured;
}
