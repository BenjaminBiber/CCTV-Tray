namespace CctvTray.Core.Bridge;

/// <summary>Web → Host <c>tile.state</c>: eine Kachel hat ihren Zustand gewechselt.</summary>
/// <param name="Channel">Kanalnummer.</param>
/// <param name="CameraId">ID der Kamera.</param>
/// <param name="State"><c>idle</c>, <c>connecting</c>, <c>live</c> oder <c>nosignal</c>.</param>
/// <param name="Reason">Grund bei <c>nosignal</c>, etwa <c>codec</c>, <c>http 404</c> oder <c>stall</c>.</param>
public sealed record TileStateMessage(int Channel, Guid CameraId, string State, string? Reason) : WebMessage;
