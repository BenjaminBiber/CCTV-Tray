using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CctvTray.Core.Settings;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Daten des Zonen-Editors (specs/003 US3): aktuelles Standbild der Kamera, Arbeitskopie der Ignorier-Zonen in
/// relativen Koordinaten 0–1. Erst „Übernehmen“ liefert <see cref="Result"/>; Abbrechen verwirft die Kopie.
/// </summary>
public sealed partial class ZoneEditorViewModel : ObservableObject
{
    private readonly Func<CancellationToken, Task<byte[]?>> _grab;

    /// <summary>Erzeugt die Daten.</summary>
    /// <param name="cameraName">Name der Kamera für den Titel.</param>
    /// <param name="zones">Bisherige Zonen.</param>
    /// <param name="grab">Lädt das aktuelle Standbild als JPEG; <c>null</c> = offline.</param>
    public ZoneEditorViewModel(string cameraName, IEnumerable<IgnoreZone> zones, Func<CancellationToken, Task<byte[]?>> grab)
    {
        _grab = grab;
        Title = $"Zonen bearbeiten – {cameraName} – CCTV Tray";
        Zones = new ObservableCollection<IgnoreZone>(zones.Take(CameraMotionSettings.MaxIgnoreZones).Select(z => z with { }));
        Zones.CollectionChanged += (_, _) => OnPropertyChanged(nameof(Status));
    }

    /// <summary>Titel des Fensters.</summary>
    public string Title { get; }

    /// <summary>Arbeitskopie der Zonen in Zeichenreihenfolge.</summary>
    public ObservableCollection<IgnoreZone> Zones { get; }

    /// <summary>Standbild der Kamera.</summary>
    [ObservableProperty]
    public partial BitmapSource? Image { get; set; }

    /// <summary>Das Standbild wird geladen.</summary>
    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    /// <summary>Fehlermeldung, wenn kein Bild kam; leer sonst.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string Error { get; set; } = "";

    /// <summary>Es gibt eine Fehlermeldung (Knopf „Erneut versuchen“).</summary>
    public bool HasError => Error.Length > 0;

    /// <summary>Weitere Zonen dürfen aufgezogen werden.</summary>
    public bool CanAdd => Zones.Count < CameraMotionSettings.MaxIgnoreZones;

    /// <summary>Zählerzeile unter dem Bild.</summary>
    public string Status => $"{Zones.Count} von {CameraMotionSettings.MaxIgnoreZones} Zonen – Rechteck aufziehen, Ecken ziehen, Entf löscht";

    /// <summary>Ergebnis nach „Übernehmen“.</summary>
    public IReadOnlyList<IgnoreZone>? Result { get; private set; }

    /// <summary>Lädt das Standbild (Ladeanzeige, Fehlermeldung bei Offline-Kamera).</summary>
    /// <param name="cancellationToken">Abbruch beim Schließen.</param>
    /// <returns>Abschluss.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        IsLoading = true;
        Error = "";
        try
        {
            var bytes = await _grab(cancellationToken).ConfigureAwait(true);
            if (bytes is null)
            {
                Error = "Kein Bild: Die Kamera ist offline oder nicht erreichbar.";
                return;
            }

            Image = Decode(bytes);
        }
        catch (OperationCanceledException)
        {
            // Fenster geschlossen.
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            Error = $"Kein Bild: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>Übernimmt die Arbeitskopie als <see cref="Result"/>.</summary>
    public void Apply() => Result = [.. Zones];

    private static BitmapImage Decode(byte[] bytes)
    {
        var image = new BitmapImage();
        using var stream = new MemoryStream(bytes);
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }
}
