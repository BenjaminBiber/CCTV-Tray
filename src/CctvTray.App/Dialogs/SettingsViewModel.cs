using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CctvTray.Core.Settings;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Daten des Einstellungsdialogs: Zeiten aus data-model.md › PlaybackSettings, Hotkey und Snapshot-Ordner.
/// Gespeichert wird nur eine Konfiguration, die <see cref="SettingsValidator"/> akzeptiert.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsStore _store;

    /// <summary>
    /// Übernimmt die aktuelle Konfiguration.
    /// </summary>
    /// <param name="store">Konfiguration, in die gespeichert wird.</param>
    public SettingsViewModel(SettingsStore store)
    {
        _store = store;
        var current = store.Current;
        GraceSeconds = current.Playback.GraceSeconds;
        RetrySeconds = current.Playback.RetrySeconds;
        StallSeconds = current.Playback.StallSeconds;
        SequencerSeconds = current.Playback.SequencerSeconds;
        Hotkey = current.Hotkey;
        SnapshotFolder = current.SnapshotFolder ?? "";
        MotionAutoOpen = current.Motion.AutoOpen;
        MotionAutoSwitch = current.Motion.AutoSwitch;
    }

    /// <summary>„Bei Bewegung Monitor öffnen“.</summary>
    [ObservableProperty]
    public partial bool MotionAutoOpen { get; set; }

    /// <summary>„Bei Bewegung auf Kamera umschalten“.</summary>
    [ObservableProperty]
    public partial bool MotionAutoSwitch { get; set; }

    /// <summary>Gespeichert; der Dialog schließt sich.</summary>
    public event EventHandler? Saved;

    /// <summary>Nachlauf in Sekunden.</summary>
    [ObservableProperty]
    public partial int GraceSeconds { get; set; }

    /// <summary>Neuversuch in Sekunden.</summary>
    [ObservableProperty]
    public partial int RetrySeconds { get; set; }

    /// <summary>Stillstand in Sekunden.</summary>
    [ObservableProperty]
    public partial int StallSeconds { get; set; }

    /// <summary>Sequencer-Intervall in Sekunden.</summary>
    [ObservableProperty]
    public partial int SequencerSeconds { get; set; }

    /// <summary>Hotkey-Text; leer = aus.</summary>
    [ObservableProperty]
    public partial string Hotkey { get; set; }

    /// <summary>Snapshot-Ordner; leer = Standard.</summary>
    [ObservableProperty]
    public partial string SnapshotFolder { get; set; }

    /// <summary>Fehlermeldungen der letzten Prüfung.</summary>
    [ObservableProperty]
    public partial string Errors { get; set; } = "";

    /// <summary>Prüft und speichert.</summary>
    [RelayCommand]
    private void Save()
    {
        var current = _store.Current;
        var updated = current with
        {
            Playback = current.Playback with
            {
                GraceSeconds = GraceSeconds,
                RetrySeconds = RetrySeconds,
                StallSeconds = StallSeconds,
                SequencerSeconds = SequencerSeconds,
            },
            Hotkey = Hotkey.Trim(),
            SnapshotFolder = string.IsNullOrWhiteSpace(SnapshotFolder) ? null : SnapshotFolder.Trim(),
            Motion = current.Motion with { AutoOpen = MotionAutoOpen, AutoSwitch = MotionAutoSwitch },
        };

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
        catch (InvalidOperationException ex)
        {
            Errors = ex.Message;
            return;
        }

        Errors = "";
        Saved?.Invoke(this, EventArgs.Empty);
    }
}
