namespace CctvTray.Core.Bridge;

/// <summary>Ergebnis von <see cref="BridgeProtocol.Parse"/>.</summary>
/// <param name="Status">Ob die Nachricht gelesen werden konnte.</param>
/// <param name="Message">Die Nachricht bei <see cref="BridgeParseStatus.Ok"/>, sonst <see langword="null"/>.</param>
/// <param name="Type">Der gelesene <c>type</c>, falls vorhanden.</param>
/// <param name="Error">Kurzer Grund bei <see cref="BridgeParseStatus.Invalid"/>.</param>
public sealed record BridgeParseResult(BridgeParseStatus Status, WebMessage? Message, string? Type, string? Error);
