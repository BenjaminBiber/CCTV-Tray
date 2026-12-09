namespace CctvTray.Core.Bridge;

/// <summary>Host → Web <c>motion.view</c>: Ansicht wegen Bewegung umschalten oder zurücknehmen.</summary>
/// <param name="Action"><c>select</c> (Einzelansicht der Kamera) oder <c>restore</c> (vorherige Ansicht).</param>
/// <param name="CameraId">Kamera bei <c>select</c>, sonst <c>null</c>.</param>
public sealed record MotionViewMessage(string Action, Guid? CameraId) : HostMessage;
