namespace CctvTray.Core.Motion;

/// <summary>
/// Abbildung Abspielposition → roter Rahmen der Vollbild-Ansicht (specs/003 FR-213): zwischen zwei Spurpunkten, die
/// höchstens <see cref="Window"/> auseinanderliegen, wird linear interpoliert; sonst gilt der nächste Punkt innerhalb
/// der halben Spanne (±0,5 s). Liegt kein Punkt nahe genug, gibt es keinen Rahmen.
/// </summary>
public static class TrackInterpolator
{
    /// <summary>Größter Abstand zweier Punkte, zwischen denen interpoliert wird (zweimal die Toleranz von 0,5 s).</summary>
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(1);

    /// <summary>Rahmen zur Abspielposition.</summary>
    /// <param name="points">Spurpunkte, nach Zeit aufsteigend.</param>
    /// <param name="position">Position im Clip.</param>
    /// <returns>Rahmen relativ zum Bild oder <c>null</c>.</returns>
    public static MotionBox? BoxAt(IReadOnlyList<MotionTrackPoint> points, TimeSpan position)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Count == 0)
        {
            return null;
        }

        var ms = position.TotalMilliseconds;
        var window = Window.TotalMilliseconds;
        var after = FirstAfter(points, ms);
        var before = after > 0 ? points[after - 1] : null;
        var next = after < points.Count ? points[after] : null;

        if (before is not null && next is not null && next.OffsetMs - before.OffsetMs <= window)
        {
            var span = next.OffsetMs - before.OffsetMs;
            var t = span <= 0 ? 0 : (ms - before.OffsetMs) / span;
            return new MotionBox(
                Lerp(before.X, next.X, t),
                Lerp(before.Y, next.Y, t),
                Lerp(before.Width, next.Width, t),
                Lerp(before.Height, next.Height, t));
        }

        var nearest = Nearest(before, next, ms);
        return nearest is not null && Math.Abs(nearest.OffsetMs - ms) <= window / 2
            ? new MotionBox(nearest.X, nearest.Y, nearest.Width, nearest.Height)
            : null;
    }

    // Index des ersten Punkts mit OffsetMs > ms (binäre Suche).
    private static int FirstAfter(IReadOnlyList<MotionTrackPoint> points, double ms)
    {
        int lo = 0, hi = points.Count;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (points[mid].OffsetMs <= ms)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        return lo;
    }

    private static MotionTrackPoint? Nearest(MotionTrackPoint? before, MotionTrackPoint? next, double ms) =>
        before is null ? next
        : next is null ? before
        : ms - before.OffsetMs <= next.OffsetMs - ms ? before : next;

    private static double Lerp(double a, double b, double t) => a + ((b - a) * t);
}
