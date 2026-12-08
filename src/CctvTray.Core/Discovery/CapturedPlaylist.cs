namespace CctvTray.Core.Discovery;

/// <summary>Eine bei der Erkennung mitgeschnittene und geladene Playlist (research.md › R8).</summary>
/// <param name="Url">Adresse, unter der die Playlist geladen wurde.</param>
/// <param name="Content">Inhalt der Antwort.</param>
public sealed record CapturedPlaylist(Uri Url, string Content);
