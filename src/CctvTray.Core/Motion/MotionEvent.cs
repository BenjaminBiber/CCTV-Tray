namespace CctvTray.Core.Motion;

/// <summary>Ein gespeichertes Bewegungsereignis (specs/003 › MotionEvent); Bildpfade relativ zum Ereignisordner.</summary>
public sealed record MotionEvent
{
    /// <summary>Eindeutige ID; Beginn- und Endzeile im Index tragen dieselbe.</summary>
    public Guid Id { get; init; }

    /// <summary>ID der Kamera.</summary>
    public Guid CameraId { get; init; }

    /// <summary>Name der Kamera zum Zeitpunkt des Ereignisses.</summary>
    public string CameraName { get; init; } = "";

    /// <summary>Beginn (UTC).</summary>
    public DateTimeOffset StartUtc { get; init; }

    /// <summary>Ende (UTC); <c>null</c>, solange die Bewegung läuft oder die App vorher beendet wurde.</summary>
    public DateTimeOffset? EndUtc { get; init; }

    /// <summary>Größter Anteil geänderter Fläche (0–1).</summary>
    public double Peak { get; init; }

    /// <summary>Bild in voller Auflösung, relativ zum Ereignisordner; <c>null</c> = keins.</summary>
    public string? ImageFile { get; init; }

    /// <summary>Vorschaubild, relativ zum Ereignisordner; <c>null</c> = keins.</summary>
    public string? ThumbFile { get; init; }
}
