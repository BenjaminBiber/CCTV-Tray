namespace CctvTray.Core.Bridge;

/// <summary>Host → Web <c>visibility</c>: das Flyout wurde gezeigt oder versteckt.</summary>
/// <param name="Visible">Ob das Flyout sichtbar ist.</param>
public sealed record VisibilityMessage(bool Visible) : HostMessage;
