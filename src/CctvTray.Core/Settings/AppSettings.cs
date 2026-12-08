namespace CctvTray.Core.Settings;

/// <summary>Wurzelobjekt der Konfigurationsdatei <c>settings.json</c> (data-model.md › AppSettings).</summary>
public sealed record AppSettings
{
    /// <summary>Aktuelle Version des Dateiformats.</summary>
    public const int CurrentSchemaVersion = 2;

    /// <summary>Version des Dateiformats.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Konfigurierte Kameras in Listenreihenfolge (max. 32).</summary>
    public IReadOnlyList<Camera> Cameras { get; set; } = [];

    /// <summary>Einstellungen des Flyouts.</summary>
    public FlyoutSettings Flyout { get; set; } = new();

    /// <summary>Darstellung (Farblook und Effekte).</summary>
    public AppearanceSettings Appearance { get; set; } = new();

    /// <summary>Zeiten für Wiedergabe, Wiederverbindung und Sequencer.</summary>
    public PlaybackSettings Playback { get; set; } = new();

    /// <summary>Senden der eigenen Webcam; fehlt der Abschnitt, gelten die Standardwerte.</summary>
    public StreamSettings Stream { get; set; } = new();

    /// <summary>Bewegungserkennung global; fehlt der Abschnitt, gelten die Standardwerte.</summary>
    public MotionSettings Motion { get; set; } = new();

    /// <summary>Globaler Hotkey, z. B. <c>Ctrl+Alt+K</c>; leerer String = aus.</summary>
    public string Hotkey { get; set; } = "Ctrl+Alt+K";

    /// <summary>Absoluter Ordner für Snapshots; <c>null</c> = <c>Bilder\CCTV Tray</c>.</summary>
    public string? SnapshotFolder { get; set; }

    /// <summary>Zeitpunkt der letzten Update-Prüfung (UTC).</summary>
    public DateTimeOffset? LastUpdateCheckUtc { get; set; }
}
