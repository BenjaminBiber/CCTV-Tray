namespace CctvTray.App.Dialogs;

/// <summary>Eintrag im Kamerafilter des Fensters „Bewegungen…“.</summary>
/// <param name="CameraId">Kamera oder <c>null</c> für „Alle Kameras“.</param>
/// <param name="Name">Anzeigename.</param>
public sealed record MotionCameraFilter(Guid? CameraId, string Name)
{
    /// <summary>Eintrag „Alle Kameras“.</summary>
    public static MotionCameraFilter All { get; } = new(null, "Alle Kameras");

    /// <inheritdoc />
    public override string ToString() => Name;
}
