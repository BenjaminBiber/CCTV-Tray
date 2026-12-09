namespace CctvTray.Core.Motion;

/// <summary>Rechteck einer Ignorier-Zone in Pixeln der Anzeige (Zonen-Editor).</summary>
/// <param name="X">Linke Kante.</param>
/// <param name="Y">Obere Kante.</param>
/// <param name="Width">Breite.</param>
/// <param name="Height">Höhe.</param>
public readonly record struct ZoneRect(double X, double Y, double Width, double Height)
{
    /// <summary>Rechte Kante.</summary>
    public double Right => X + Width;

    /// <summary>Untere Kante.</summary>
    public double Bottom => Y + Height;

    /// <summary>Gibt an, ob der Punkt im Rechteck liegt (Kanten eingeschlossen).</summary>
    /// <param name="x">Spalte.</param>
    /// <param name="y">Zeile.</param>
    /// <returns><c>true</c>, wenn der Punkt innen liegt.</returns>
    public bool Contains(double x, double y) => x >= X && x <= Right && y >= Y && y <= Bottom;
}
