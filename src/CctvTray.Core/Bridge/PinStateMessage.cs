namespace CctvTray.Core.Bridge;

/// <summary>Host → Web <c>pin.state</c>: ob das Flyout angepinnt ist.</summary>
/// <param name="Pinned">Ob das Flyout angepinnt ist.</param>
public sealed record PinStateMessage(bool Pinned) : HostMessage;
