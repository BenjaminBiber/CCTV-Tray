namespace CctvTray.Core.Placement;

/// <summary>
/// Größenänderung des Flyouts (FR-006): Seitenverhältnis 16:9, rechte untere Ecke verankert,
/// Breite zwischen <see cref="FlyoutPlacement.MinWidthDip"/> und 80 % der Arbeitsfläche.
/// </summary>
public static class FlyoutSizing
{
    /// <summary>Erzwingt 16:9 und die Grenzen für ein beim Ziehen vorgeschlagenes Rechteck.</summary>
    /// <param name="proposed">Vom System vorgeschlagenes Rechteck in physischen Pixeln.</param>
    /// <param name="anchor">Rechteck vor dem Ziehen; dessen rechte untere Ecke bleibt stehen.</param>
    /// <param name="edge">Gezogene Kante bzw. Ecke.</param>
    /// <param name="dpiScale">DPI-Faktor des Monitors.</param>
    /// <param name="workRect">Arbeitsfläche des Monitors.</param>
    /// <returns>Das erlaubte Rechteck.</returns>
    public static PixelRect Constrain(PixelRect proposed, PixelRect anchor, SizingEdge edge, double dpiScale, PixelRect workRect)
    {
        double width = edge switch
        {
            SizingEdge.Left => proposed.Width,
            SizingEdge.Top => proposed.Height * 16.0 / 9.0,
            _ => Math.Max(proposed.Width, proposed.Height * 16.0 / 9.0),
        };
        return Resize(anchor, width, dpiScale, workRect);
    }

    /// <summary>Setzt eine Breite in Pixeln (begrenzt) bei verankerter rechter unterer Ecke.</summary>
    /// <param name="anchor">Aktuelles Rechteck.</param>
    /// <param name="widthPx">Gewünschte Breite in physischen Pixeln.</param>
    /// <param name="dpiScale">DPI-Faktor des Monitors.</param>
    /// <param name="workRect">Arbeitsfläche des Monitors.</param>
    /// <returns>Das neue Rechteck mit Höhe = Breite × 9/16.</returns>
    public static PixelRect Resize(PixelRect anchor, double widthPx, double dpiScale, PixelRect workRect)
    {
        var dpi = dpiScale > 0 ? dpiScale : 1.0;
        var max = Math.Max(FlyoutPlacement.MaxWidthPx(workRect), FlyoutPlacement.MinWidthDip * dpi);
        var clamped = Math.Clamp(widthPx, FlyoutPlacement.MinWidthDip * dpi, max);
        var width = (int)Math.Round(clamped);
        var height = (int)Math.Round(clamped * 9.0 / 16.0);
        return new PixelRect(anchor.Right - width, anchor.Bottom - height, anchor.Right, anchor.Bottom);
    }
}
