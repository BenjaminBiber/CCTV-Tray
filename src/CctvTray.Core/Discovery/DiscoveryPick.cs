namespace CctvTray.Core.Discovery;

/// <summary>Ein im Dialog zur Übernahme ausgewählter Stream mit dem (ggf. bearbeiteten) Namen.</summary>
/// <param name="StreamUrl">Adresse der Playlist.</param>
/// <param name="Name">Gewünschter Name.</param>
public sealed record DiscoveryPick(string StreamUrl, string Name);
