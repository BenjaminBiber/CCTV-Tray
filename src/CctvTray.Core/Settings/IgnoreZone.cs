namespace CctvTray.Core.Settings;

/// <summary>Rechteck, in dem keine Bewegung gemeldet wird; alle Werte relativ zum Bild (0–1).</summary>
public sealed record IgnoreZone
{
    /// <summary>Linke Kante (0–1).</summary>
    public double X { get; set; }

    /// <summary>Obere Kante (0–1).</summary>
    public double Y { get; set; }

    /// <summary>Breite (0–1).</summary>
    public double Width { get; set; }

    /// <summary>Höhe (0–1).</summary>
    public double Height { get; set; }
}
