using CctvTray.Core.Motion;

namespace CctvTray.Core.Bridge;

/// <summary>Host → Web <c>motion.state</c>: Bewegung einer Kamera hat begonnen oder geendet (Kachel-Markierung).</summary>
/// <param name="CameraId">Kamera.</param>
/// <param name="Active"><c>true</c> beim Beginn, <c>false</c> beim Ende.</param>
/// <param name="Box">Umrandung der Änderung (relativ 0–1) oder <c>null</c>.</param>
public sealed record MotionStateMessage(Guid CameraId, bool Active, MotionBox? Box) : HostMessage;
