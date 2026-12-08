using CommunityToolkit.Mvvm.ComponentModel;
using CctvTray.Core.Settings;

namespace CctvTray.App.Dialogs;

/// <summary>Eine Zeile der Kameraliste: Kanal, Name, Status und Schalter „aktiv“.</summary>
public sealed partial class CameraRow : ObservableObject
{
    /// <summary>
    /// Erzeugt die Zeile.
    /// </summary>
    /// <param name="camera">Die Kamera.</param>
    public CameraRow(Camera camera)
    {
        Camera = camera;
        Enabled = camera.Enabled;
    }

    /// <summary>Wird ausgelöst, wenn der Schalter „aktiv“ umgelegt wurde.</summary>
    public event EventHandler? EnabledChanged;

    /// <summary>Die Kamera mit Name und URL; <see cref="Camera.Enabled"/> gilt aus <see cref="Enabled"/>.</summary>
    public Camera Camera { get; set; }

    /// <summary>Ob die Kamera einen Kanal belegt.</summary>
    [ObservableProperty]
    public partial bool Enabled { get; set; }

    /// <summary>Kanal als Text, etwa <c>CH 3</c>; leer für deaktivierte.</summary>
    [ObservableProperty]
    public partial string Channel { get; set; } = "";

    /// <summary>Status für die Anzeige.</summary>
    [ObservableProperty]
    public partial string Status { get; set; } = "";

    /// <summary>Anzeigename.</summary>
    public string Name => Camera.Name;

    /// <summary>Kamera mit dem aktuellen Schalterstand.</summary>
    public Camera ToCamera() => Camera with { Enabled = Enabled };

    /// <summary>Setzt die Kamera nach dem Bearbeiten neu.</summary>
    /// <param name="camera">Die bearbeitete Kamera.</param>
    public void Replace(Camera camera)
    {
        Camera = camera;
        OnPropertyChanged(nameof(Name));
    }

    partial void OnEnabledChanged(bool value) => EnabledChanged?.Invoke(this, EventArgs.Empty);
}
