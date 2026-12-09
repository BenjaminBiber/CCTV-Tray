namespace CctvTray.Core.Bridge;

/// <summary>Web → Host <c>user.interaction</c>: Der Nutzer hat geklickt, getippt oder das Kontextmenü benutzt (höchstens 1 pro Sekunde).</summary>
/// <param name="Kind"><c>pointer</c>, <c>key</c> oder <c>contextmenu</c>; optional.</param>
public sealed record UserInteractionMessage(string? Kind) : WebMessage;
