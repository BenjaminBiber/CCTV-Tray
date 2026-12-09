using System.Text.Json;

namespace CctvTray.Core.Motion;

/// <summary>
/// Spur des erkannten Bereichs zu einem Clip (Datei <c>&lt;Kamera&gt;_&lt;HHmmss&gt;.track.json</c>, specs/003 FR-212):
/// je Analysebild der Bewegung der Zeitversatz zum Clipbeginn und das umschließende Rechteck relativ zum Bild.
/// Die spätere Vollbild-Ansicht zeichnet daraus den roten Rahmen zur Clip-Zeit. Threadsicher.
/// </summary>
public sealed class MotionTrack
{
    /// <summary>Formatversion der Datei.</summary>
    public const int CurrentVersion = 1;

    private readonly List<MotionTrackPoint> _points = [];
    private readonly Lock _lock = new();

    /// <summary>Aufgenommene Punkte in Reihenfolge.</summary>
    public IReadOnlyList<MotionTrackPoint> Points
    {
        get
        {
            lock (_lock)
            {
                return [.. _points];
            }
        }
    }

    /// <summary>
    /// Zeit eines Analysebilds im Clip: Bildnummer seit dem Dekoder-Start × <see cref="MotionFfmpegArguments.FrameInterval"/>
    /// ergibt die Dekoder-Zeit, abzüglich des Clipbeginns (Beginn des ersten Clip-Segments in derselben Zeitleiste).
    /// </summary>
    /// <param name="frameIndex">Bildnummer seit dem Dekoder-Start (0 = erstes Bild).</param>
    /// <param name="clipStreamStart">Dekoder-Zeit des Clipbeginns.</param>
    /// <returns>Zeit ab Clipbeginn; negativ, wenn das Bild vor dem Clip liegt.</returns>
    public static TimeSpan ClipTimeOf(long frameIndex, TimeSpan clipStreamStart) =>
        frameIndex * MotionFfmpegArguments.FrameInterval - clipStreamStart;

    /// <summary>Nimmt den Bereich eines Analysebilds auf; Bilder vor dem Clipbeginn werden übergangen.</summary>
    /// <param name="clipTime">Zeit ab Clipbeginn.</param>
    /// <param name="box">Erkannter Bereich (relativ 0–1).</param>
    public void Add(TimeSpan clipTime, MotionBox box)
    {
        if (clipTime < TimeSpan.Zero)
        {
            return;
        }

        lock (_lock)
        {
            _points.Add(new MotionTrackPoint((long)Math.Round(clipTime.TotalMilliseconds), box.X, box.Y, box.Width, box.Height));
        }
    }

    /// <summary>Serialisiert die Punkte bis einschließlich <paramref name="duration"/> (Länge des Clips).</summary>
    /// <param name="duration">Länge des Clips; spätere Punkte gehören nicht dazu.</param>
    /// <returns>JSON-Text.</returns>
    public string Serialize(TimeSpan duration)
    {
        var limit = (long)Math.Round(duration.TotalMilliseconds);
        var file = new MotionTrackFile(CurrentVersion, [.. Points.Where(p => p.OffsetMs <= limit)]);
        return JsonSerializer.Serialize(file, MotionTrackJsonContext.Default.MotionTrackFile);
    }

    /// <summary>Liest eine Spur-Datei.</summary>
    /// <param name="json">JSON-Text.</param>
    /// <returns>Die Punkte oder <c>null</c>, wenn der Text keine Spur ist.</returns>
    public static IReadOnlyList<MotionTrackPoint>? Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, MotionTrackJsonContext.Default.MotionTrackFile)?.Points;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
