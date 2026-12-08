namespace CctvTray.Core.Placement;

/// <summary>Rechteck in physischen Bildschirmpixeln (rechts/unten exklusiv wie Win32 <c>RECT</c>).</summary>
/// <param name="Left">Linke Kante.</param>
/// <param name="Top">Obere Kante.</param>
/// <param name="Right">Rechte Kante.</param>
/// <param name="Bottom">Untere Kante.</param>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    /// <summary>Breite in Pixeln.</summary>
    public int Width => Right - Left;

    /// <summary>Höhe in Pixeln.</summary>
    public int Height => Bottom - Top;

    /// <summary>Horizontale Mitte.</summary>
    public double CenterX => (Left + Right) / 2.0;

    /// <summary>Vertikale Mitte.</summary>
    public double CenterY => (Top + Bottom) / 2.0;
}
