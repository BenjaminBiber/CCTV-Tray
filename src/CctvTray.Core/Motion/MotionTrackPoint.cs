namespace CctvTray.Core.Motion;

/// <summary>Erkannter Bereich eines Analysebilds in der Spur eines Clips (<see cref="MotionTrack"/>).</summary>
/// <param name="OffsetMs">Zeitversatz zum Clipbeginn in Millisekunden.</param>
/// <param name="X">Linke Kante relativ zur Bildbreite (0–1).</param>
/// <param name="Y">Obere Kante relativ zur Bildhöhe (0–1).</param>
/// <param name="Width">Breite relativ (0–1).</param>
/// <param name="Height">Höhe relativ (0–1).</param>
public sealed record MotionTrackPoint(long OffsetMs, double X, double Y, double Width, double Height);
