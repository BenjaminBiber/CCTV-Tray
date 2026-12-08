namespace CctvTray.Core.Bridge;

/// <summary>Host → Web <c>snapshot.saved</c>: der Schnappschuss wurde geschrieben.</summary>
/// <param name="Channel">Kanal, von dem der Schnappschuss stammt.</param>
/// <param name="FileName">Dateiname ohne Ordner.</param>
public sealed record SnapshotSavedMessage(int Channel, string FileName) : HostMessage;
