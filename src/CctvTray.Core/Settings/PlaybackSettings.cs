namespace CctvTray.Core.Settings;

/// <summary>Zeiten für Wiedergabe (data-model.md › PlaybackSettings).</summary>
public sealed record PlaybackSettings
{
    /// <summary>Nachlauf nach dem Schließen in Sekunden (0–600).</summary>
    public int GraceSeconds { get; set; } = 60;

    /// <summary>Abstand der Wiederverbindungsversuche in Sekunden (5–300).</summary>
    public int RetrySeconds { get; set; } = 30;

    /// <summary>Stillstand, ab dem ein Stream als ausgefallen gilt, in Sekunden (5–60).</summary>
    public int StallSeconds { get; set; } = 10;

    /// <summary>Anzeigedauer je Kanal im Sequencer in Sekunden (3–120).</summary>
    public int SequencerSeconds { get; set; } = 10;
}
