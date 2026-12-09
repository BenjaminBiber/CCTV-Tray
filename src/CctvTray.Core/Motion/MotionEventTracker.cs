namespace CctvTray.Core.Motion;

/// <summary>
/// Führt das laufende Bewegungsereignis einer Kamera: legt es beim Beginn mit Bildpfaden an, merkt sich die größte
/// Fläche und schließt es beim Ende. Nicht threadsicher (eine Pipeline, ein Frame-Leser).
/// </summary>
/// <param name="cameraId">ID der Kamera.</param>
/// <param name="timeZone">Zeitzone für die Bildpfade (<c>null</c> = lokal).</param>
public sealed class MotionEventTracker(Guid cameraId, TimeZoneInfo? timeZone = null)
{
    private readonly TimeZoneInfo _timeZone = timeZone ?? TimeZoneInfo.Local;
    private MotionEvent? _current;

    /// <summary>Das offene Ereignis oder <c>null</c>.</summary>
    public MotionEvent? Current => _current;

    /// <summary>Beginnt ein Ereignis; ein noch offenes wird verworfen.</summary>
    /// <param name="cameraName">Aktueller Name der Kamera.</param>
    /// <param name="startUtc">Beginn.</param>
    /// <param name="fraction">Fläche des auslösenden Frames.</param>
    /// <returns>Das neue Ereignis mit Bildpfaden relativ zum Ereignisordner.</returns>
    public MotionEvent Start(string cameraName, DateTimeOffset startUtc, double fraction)
    {
        var local = TimeZoneInfo.ConvertTime(startUtc, _timeZone).DateTime;
        _current = new MotionEvent
        {
            Id = Guid.NewGuid(),
            CameraId = cameraId,
            CameraName = cameraName,
            StartUtc = startUtc,
            Peak = fraction,
            ImageFile = MotionEventStore.ImageFileName(cameraName, local, thumbnail: false),
            ThumbFile = MotionEventStore.ImageFileName(cameraName, local, thumbnail: true),
        };
        return _current;
    }

    /// <summary>Relative Pfade von Clip und Spur eines Ereignisses (neben dem Ereignisbild, gleiche Zeitzone).</summary>
    /// <param name="motionEvent">Ereignis.</param>
    /// <returns>Clip- und Spurdatei relativ zum Ereignisordner.</returns>
    public (string ClipFile, string TrackFile) ClipFilesOf(MotionEvent motionEvent)
    {
        ArgumentNullException.ThrowIfNull(motionEvent);
        var local = TimeZoneInfo.ConvertTime(motionEvent.StartUtc, _timeZone).DateTime;
        return (MotionEventStore.ClipFileName(motionEvent.CameraName, local), MotionEventStore.TrackFileName(motionEvent.CameraName, local));
    }

    /// <summary>Nimmt die Fläche eines Frames während der Bewegung auf.</summary>
    /// <param name="fraction">Anteil geänderter Fläche.</param>
    public void Observe(double fraction)
    {
        if (_current is { } current && fraction > current.Peak)
        {
            _current = current with { Peak = fraction };
        }
    }

    /// <summary>Vermerkt, dass das Ereignisbild nicht erzeugt werden konnte.</summary>
    public void DropImages()
    {
        if (_current is { } current)
        {
            _current = current with { ImageFile = null, ThumbFile = null };
        }
    }

    /// <summary>Schließt das offene Ereignis.</summary>
    /// <param name="endUtc">Ende.</param>
    /// <returns>Das vollständige Ereignis oder <c>null</c>, wenn keins offen war.</returns>
    public MotionEvent? End(DateTimeOffset endUtc)
    {
        if (_current is not { } current)
        {
            return null;
        }

        _current = null;
        return current with { EndUtc = endUtc < current.StartUtc ? current.StartUtc : endUtc };
    }
}
