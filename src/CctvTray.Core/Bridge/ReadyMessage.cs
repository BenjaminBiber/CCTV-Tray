namespace CctvTray.Core.Bridge;

/// <summary>Web → Host <c>ready</c>: die Seite ist geladen.</summary>
/// <param name="HlsVersion">Version von hls.js.</param>
public sealed record ReadyMessage(string? HlsVersion) : WebMessage;
