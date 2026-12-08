namespace CctvTray.Core.Placement;

/// <summary>Kante bzw. Ecke, an der das Flyout gezogen wird (rechts und unten bleiben verankert).</summary>
public enum SizingEdge
{
    /// <summary>Linke Kante (<c>WMSZ_LEFT</c>).</summary>
    Left,

    /// <summary>Obere Kante (<c>WMSZ_TOP</c>).</summary>
    Top,

    /// <summary>Obere linke Ecke (<c>WMSZ_TOPLEFT</c>).</summary>
    TopLeft,
}
