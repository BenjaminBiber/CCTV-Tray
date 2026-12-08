namespace CctvTray.Core.Motion;

/// <summary>Umschließendes Rechteck der geänderten Pixel, relativ zum Bild (0–1).</summary>
/// <param name="X">Linke Kante.</param>
/// <param name="Y">Obere Kante.</param>
/// <param name="Width">Breite.</param>
/// <param name="Height">Höhe.</param>
public readonly record struct MotionBox(double X, double Y, double Width, double Height);
