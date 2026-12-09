using CctvTray.Core.Motion;

namespace CctvTray.App.Motion;

/// <summary>Bewegung einer Kamera hat begonnen oder geendet.</summary>
/// <param name="cameraId">Kamera.</param>
/// <param name="active"><c>true</c> beim Beginn, <c>false</c> beim Ende.</param>
/// <param name="fraction">Anteil geänderter Fläche des auslösenden Frames.</param>
/// <param name="box">Umrandung der Änderung (relativ) oder <c>null</c>.</param>
public sealed class MotionChangedEventArgs(Guid cameraId, bool active, double fraction, MotionBox? box) : EventArgs
{
    /// <summary>Kamera.</summary>
    public Guid CameraId { get; } = cameraId;

    /// <summary><c>true</c> beim Beginn, <c>false</c> beim Ende.</summary>
    public bool Active { get; } = active;

    /// <summary>Anteil geänderter Fläche des auslösenden Frames.</summary>
    public double Fraction { get; } = fraction;

    /// <summary>Umrandung der Änderung (relativ) oder <c>null</c>.</summary>
    public MotionBox? Box { get; } = box;
}
