namespace CctvTray.Core.Bridge;

/// <summary>Host → Web <c>snapshot.failed</c>: der Schnappschuss konnte nicht geschrieben werden.</summary>
/// <param name="Channel">Kanal, von dem der Schnappschuss stammt.</param>
/// <param name="Reason">Kurzer Grund.</param>
public sealed record SnapshotFailedMessage(int Channel, string Reason) : HostMessage;
