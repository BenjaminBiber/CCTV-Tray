using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CctvTray.Core.Bridge;
using CctvTray.Core.Settings;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Daten des Dialogs „Kameras verwalten“: Liste mit Kanal, Name und Status, Sortieren, Aktivieren,
/// Löschen und Speichern über <see cref="SettingsStore"/> (FR-030). Solange <c>settings.json</c> ungültig ist,
/// ist der Dialog gesperrt.
/// </summary>
public sealed partial class CamerasViewModel : ObservableObject
{
    private readonly SettingsStore _store;

    /// <summary>
    /// Übernimmt die Kameras der aktuellen Konfiguration.
    /// </summary>
    /// <param name="store">Konfiguration, in die gespeichert wird.</param>
    public CamerasViewModel(SettingsStore store)
    {
        _store = store;
        foreach (var camera in store.Current.Cameras)
        {
            Rows.Add(CreateRow(camera));
        }

        IsLocked = store.IsFileInvalid;
        LockMessage = store.IsFileInvalid
            ? $"{store.LastError}\nBitte zuerst die Datei korrigieren (Tray-Menü → Konfigurationsdatei öffnen, danach neu laden)."
            : "";
        Renumber();
    }

    /// <summary>Gespeichert; der Dialog schließt sich.</summary>
    public event EventHandler? Saved;

    /// <summary>Kameras in Listenreihenfolge.</summary>
    public ObservableCollection<CameraRow> Rows { get; } = [];

    /// <summary>Ausgewählte Zeile; <c>-1</c> ohne Auswahl.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MoveUpCommand), nameof(MoveDownCommand), nameof(DeleteCommand))]
    public partial int SelectedIndex { get; set; } = -1;

    /// <summary>Gesperrt, weil die Datei ungültig ist.</summary>
    public bool IsLocked { get; }

    /// <summary>Bearbeiten erlaubt (Gegenteil von <see cref="IsLocked"/>).</summary>
    public bool IsEditable => !IsLocked;

    /// <summary>Hinweis zur Sperre.</summary>
    public string LockMessage { get; }

    /// <summary>Hinweis, wenn mehr als 9 Kameras aktiviert sind.</summary>
    [ObservableProperty]
    public partial string GridHint { get; set; } = "";

    /// <summary>Fehlermeldungen der letzten Prüfung.</summary>
    [ObservableProperty]
    public partial string Errors { get; set; } = "";

    /// <summary>Alle Kameras in Listenreihenfolge.</summary>
    public IReadOnlyList<Camera> Cameras => Rows.Select(row => row.ToCamera()).ToList();

    /// <summary>Kameras außer der an <paramref name="index"/> (für die Doppelprüfung der URL).</summary>
    /// <param name="index">Ausgenommene Position; <c>-1</c> für keine.</param>
    public IReadOnlyList<Camera> CamerasExcept(int index) =>
        Rows.Where((_, i) => i != index).Select(row => row.ToCamera()).ToList();

    /// <summary>Hängt eine neue Kamera an und wählt sie aus.</summary>
    /// <param name="camera">Die Kamera.</param>
    public void Add(Camera camera)
    {
        Rows.Add(CreateRow(camera));
        SelectedIndex = Rows.Count - 1;
        Renumber();
    }

    /// <summary>Ersetzt die Kamera an einer Position.</summary>
    /// <param name="index">Position.</param>
    /// <param name="camera">Bearbeitete Kamera.</param>
    public void Replace(int index, Camera camera)
    {
        Rows[index].Replace(camera);
        Renumber();
    }

    /// <summary>Verschiebt die Auswahl nach oben.</summary>
    [RelayCommand(CanExecute = nameof(CanMoveUp))]
    private void MoveUp() => Move(-1);

    /// <summary>Verschiebt die Auswahl nach unten.</summary>
    [RelayCommand(CanExecute = nameof(CanMoveDown))]
    private void MoveDown() => Move(1);

    /// <summary>Löscht die Auswahl.</summary>
    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Delete()
    {
        var index = SelectedIndex;
        Rows.RemoveAt(index);
        SelectedIndex = Math.Min(index, Rows.Count - 1);
        Renumber();
    }

    /// <summary>Prüft und speichert die Liste.</summary>
    [RelayCommand]
    private void Save()
    {
        if (IsLocked)
        {
            return;
        }

        var updated = _store.Current with { Cameras = Cameras };
        var errors = SettingsValidator.Validate(updated);
        if (errors.Count > 0)
        {
            Errors = string.Join(Environment.NewLine, errors);
            return;
        }

        try
        {
            _store.Save(updated);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.IO.IOException or UnauthorizedAccessException)
        {
            Errors = ex.Message;
            return;
        }

        Errors = "";
        Saved?.Invoke(this, EventArgs.Empty);
    }

    private bool HasSelection() => !IsLocked && SelectedIndex >= 0 && SelectedIndex < Rows.Count;

    private bool CanMoveUp() => HasSelection() && SelectedIndex > 0;

    private bool CanMoveDown() => HasSelection() && SelectedIndex < Rows.Count - 1;

    private void Move(int offset)
    {
        var index = SelectedIndex;
        var target = index + offset;
        if (target < 0 || target >= Rows.Count)
        {
            return;
        }

        Rows.Move(index, target);
        SelectedIndex = target;
        Renumber();
    }

    private CameraRow CreateRow(Camera camera)
    {
        var row = new CameraRow(camera);
        row.EnabledChanged += (_, _) => Renumber();
        return row;
    }

    private void Renumber()
    {
        var cameras = Cameras;
        var channels = CameraList.Channels(cameras);
        for (var i = 0; i < Rows.Count; i++)
        {
            var channel = channels[i];
            Rows[i].Channel = channel is { } c ? $"CH {c}" : "–";
            Rows[i].Status = channel switch
            {
                null => "aus",
                > ConfigMessageFactory.MaxCameras => "nicht im Raster",
                _ => "aktiv",
            };
        }

        GridHint = CameraList.ExceedsGrid(cameras)
            ? $"Mehr als {ConfigMessageFactory.MaxCameras} Kameras aktiviert – das Raster zeigt nur die ersten {ConfigMessageFactory.MaxCameras}."
            : "";
        MoveUpCommand.NotifyCanExecuteChanged();
        MoveDownCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
    }
}
