namespace CctvTray.Core.Settings;

/// <summary>Globale Einstellungen der Bewegungserkennung (<c>motion</c>, specs/003 › MotionSettings).</summary>
public sealed record MotionSettings
{
    /// <summary>Globaler Schalter „Bewegungserkennung“.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>„Bei Bewegung Monitor öffnen“.</summary>
    public bool AutoOpen { get; set; } = true;

    /// <summary>„Bei Bewegung auf Kamera umschalten“.</summary>
    public bool AutoSwitch { get; set; } = true;

    /// <summary>Ruhe in Sekunden, bis die Ansicht zurückkehrt bzw. der Monitor schließt (5–600).</summary>
    public int QuietSeconds { get; set; } = 30;

    /// <summary>Bedienpause in Sekunden, bevor automatisch umgeschaltet wird (0–3600).</summary>
    public int InteractionGraceSeconds { get; set; } = 60;

    /// <summary>Abklingzeit in Sekunden nach dem automatischen Schließen (0–3600).</summary>
    public int ReopenCooldownSeconds { get; set; } = 120;

    /// <summary>Aufbewahrung der Ereignisse in Tagen (1–365).</summary>
    public int RetentionDays { get; set; } = 7;

    /// <summary>Höchstgröße des Ereignisordners in MB (10–100000).</summary>
    public int MaxStorageMb { get; set; } = 500;
}
