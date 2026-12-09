using CommunityToolkit.Mvvm.ComponentModel;
using CctvTray.Core.Motion;
using CctvTray.Core.Settings;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Daten des Dialogs „Kamera hinzufügen/bearbeiten“: Name, Stream-URL, Status der Live-Vorschau.
/// Gespeichert werden darf auch, wenn die Vorschau kein Signal hatte (FR-031).
/// </summary>
public sealed partial class CameraEditViewModel : ObservableObject
{
    private readonly Camera? _original;
    private readonly IReadOnlyList<Camera> _others;

    /// <summary>
    /// Erzeugt die Daten für eine neue oder eine bestehende Kamera.
    /// </summary>
    /// <param name="original">Bearbeitete Kamera; <c>null</c> für eine neue.</param>
    /// <param name="others">Die übrigen Kameras, gegen die die URL auf Doppelung geprüft wird.</param>
    /// <param name="motionAvailable"><c>false</c>, wenn ffmpeg fehlt; dann ist der Abschnitt „Bewegung“ gesperrt.</param>
    public CameraEditViewModel(Camera? original, IReadOnlyList<Camera> others, bool motionAvailable = true)
    {
        _original = original;
        _others = others;
        Name = original?.Name ?? "";
        StreamUrl = original?.StreamUrl ?? "";
        MotionAvailable = motionAvailable;
        var motion = original?.Motion ?? new CameraMotionSettings();
        MotionEnabled = motion.Enabled;
        Sensitivity = Math.Clamp(motion.Sensitivity, SensitivityProfile.Min, SensitivityProfile.Max);
        IgnoreZones = motion.IgnoreZones;
    }

    /// <summary>Bei mehr überwachten Kameras als diesen erscheint der Lasthinweis.</summary>
    public const int LoadHintAbove = 4;

    /// <summary>ID der Kamera (neue Kameras bekommen sie schon jetzt, damit der Zonen-Editor sie nutzen kann).</summary>
    public Guid CameraId { get; } = Guid.NewGuid();

    /// <summary>ID der bearbeiteten bzw. künftigen Kamera.</summary>
    public Guid EffectiveId => _original?.Id ?? CameraId;

    /// <summary><c>false</c>, wenn ffmpeg fehlt; der Abschnitt „Bewegung“ ist dann gesperrt.</summary>
    public bool MotionAvailable { get; }

    /// <summary>Hinweis bei fehlendem ffmpeg.</summary>
    public string MotionUnavailableHint => MotionAvailable
        ? ""
        : "Bewegungserkennung nicht verfügbar: ffmpeg fehlt im Programmordner (Tools\\ffmpeg).";

    /// <summary>„Bewegung erkennen“; Standard aus.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLoadHint))]
    public partial bool MotionEnabled { get; set; }

    /// <summary>Empfindlichkeit 1 (niedrig) bis 10 (hoch); Standard 5.</summary>
    [ObservableProperty]
    public partial int Sensitivity { get; set; }

    /// <summary>Ignorier-Zonen in relativen Koordinaten.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZoneCountText))]
    public partial IReadOnlyList<IgnoreZone> IgnoreZones { get; set; }

    /// <summary>Anzeige der Zonenzahl.</summary>
    public string ZoneCountText => IgnoreZones.Count switch
    {
        0 => "Keine Zonen",
        1 => "1 Zone",
        var n => $"{n} Zonen",
    };

    /// <summary>Anzahl überwachter Kameras inklusive dieser, wenn ihre Erkennung an ist.</summary>
    public int MonitoredCount => _others.Count(c => c.Enabled && c.Motion.Enabled) + (MotionEnabled ? 1 : 0);

    /// <summary>Hinweis zur Last bei mehr als <see cref="LoadHintAbove"/> überwachten Kameras.</summary>
    public bool ShowLoadHint => MotionAvailable && MotionEnabled && MonitoredCount > LoadHintAbove;

    /// <summary>Text des Lasthinweises.</summary>
    public string LoadHint => $"Hinweis: Mehr als {LoadHintAbove} überwachte Kameras erhöhen Netzlast, Prozessor- und Speicherbedarf im Hintergrund.";

    /// <summary>Titel des Fensters.</summary>
    public string Title => _original is null ? "Kamera hinzufügen – CCTV Tray" : "Kamera bearbeiten – CCTV Tray";

    /// <summary>Anzeigename.</summary>
    [ObservableProperty]
    public partial string Name { get; set; }

    /// <summary>Stream-URL der HLS-Playlist.</summary>
    [ObservableProperty]
    public partial string StreamUrl { get; set; }

    /// <summary>Fehlermeldungen der letzten Prüfung.</summary>
    [ObservableProperty]
    public partial string Errors { get; set; } = "";

    /// <summary>Status der Vorschau für die Anzeige.</summary>
    [ObservableProperty]
    public partial string PreviewStatus { get; set; } = "Keine Vorschau";

    /// <summary>Ergebnis nach erfolgreichem Speichern.</summary>
    public Camera? Result { get; private set; }

    /// <summary>
    /// Übernimmt einen Kachelzustand der Vorschau (<c>tile.state</c>).
    /// </summary>
    /// <param name="state"><c>idle</c>, <c>connecting</c>, <c>live</c> oder <c>nosignal</c>.</param>
    /// <param name="reason">Grund bei <c>nosignal</c>.</param>
    public void SetPreviewState(string state, string? reason) => PreviewStatus = state switch
    {
        "connecting" => "Verbinde …",
        "live" => "Live",
        "nosignal" => reason is { Length: > 0 } ? $"Kein Signal ({reason}) – speichern ist trotzdem möglich" : "Kein Signal – speichern ist trotzdem möglich",
        _ => "Keine Vorschau",
    };

    /// <summary>
    /// Prüft die Eingaben und setzt <see cref="Result"/>.
    /// </summary>
    /// <returns><c>true</c>, wenn gespeichert werden darf.</returns>
    public bool TrySave()
    {
        var errors = CameraList.ValidateEntry(Name, StreamUrl, _others);
        if (errors.Count > 0)
        {
            Errors = string.Join(Environment.NewLine, errors);
            return false;
        }

        Errors = "";
        var name = Name.Trim();
        var url = StreamUrl.Trim();
        var motion = (_original?.Motion ?? new CameraMotionSettings()) with
        {
            Enabled = MotionEnabled,
            Sensitivity = Math.Clamp(Sensitivity, SensitivityProfile.Min, SensitivityProfile.Max),
            IgnoreZones = [.. IgnoreZones.Take(CameraMotionSettings.MaxIgnoreZones)],
        };
        Result = _original is null
            ? new Camera { Id = CameraId, Name = name, StreamUrl = url, Motion = motion }
            : _original with { Name = name, StreamUrl = url, Motion = motion };
        return true;
    }
}
