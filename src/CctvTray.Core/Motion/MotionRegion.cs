namespace CctvTray.Core.Motion;

/// <summary>Zusammenhängende Region geänderter Pixel eines Analysebilds in Pixelkoordinaten (Grenzen einschließlich).</summary>
/// <param name="Count">Anzahl der Pixel.</param>
/// <param name="MinX">Linke Spalte.</param>
/// <param name="MinY">Obere Zeile.</param>
/// <param name="MaxX">Rechte Spalte.</param>
/// <param name="MaxY">Untere Zeile.</param>
/// <param name="Label">Kennung der Region in der Label-Karte ihres Bilds (ab 1).</param>
/// <param name="Track">Anzahl aufeinanderfolgender Bilder, über die die Region zusammenhängend überlappt (0 = keine Spur).</param>
internal readonly record struct MotionRegion(int Count, int MinX, int MinY, int MaxX, int MaxY, int Label, int Track = 1)
{
    /// <summary>
    /// Mindestanteil der Pixel, die schon zur passenden Region des vorherigen Analysebilds gehörten
    /// (Pixel-Überlappung, Entscheidung CCTV-F0004 O1).
    /// </summary>
    public const double MinPixelOverlap = 0.2;

    /// <summary>
    /// Passt die Region zeitlich zu <paramref name="other"/>? Die um 25 % vergrößerten Bounding-Boxen schneiden sich
    /// und das Flächenverhältnis liegt zwischen 1:3 und 3:1.
    /// </summary>
    /// <param name="other">Region des vorherigen Analysebilds.</param>
    /// <returns><c>true</c>, wenn beide als dasselbe Objekt gelten.</returns>
    public bool Matches(MotionRegion other)
    {
        if (Count > other.Count * 3 || other.Count > Count * 3)
        {
            return false;
        }

        // Koordinaten verdoppelt, damit die Vergrößerung um 12,5 % je Seite ganzzahlig bleibt.
        return Overlaps(Grow(MinX, MaxX), Grow(other.MinX, other.MaxX))
            && Overlaps(Grow(MinY, MaxY), Grow(other.MinY, other.MaxY));
    }

    private static (int Lo, int Hi) Grow(int min, int max)
    {
        var lo = 2 * min;
        var hi = (2 * max) + 2;
        var pad = (hi - lo + 7) / 8; // 12,5 % der Ausdehnung je Seite, aufgerundet
        return (lo - pad, hi + pad);
    }

    private static bool Overlaps((int Lo, int Hi) a, (int Lo, int Hi) b) => a.Lo < b.Hi && b.Lo < a.Hi;
}
