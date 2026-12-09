namespace CctvTray.Core.Motion;

/// <summary>
/// Clip eines Ereignisses in Arbeit: sammelt die Spur und führt Ereignis-Ende und fertigen Remux zusammen, die in
/// beliebiger Reihenfolge eintreffen. Ist der Clip vor dem Ende fertig, trägt die Endzeile ihn schon; sonst entsteht
/// danach eine weitere Zeile. Threadsicher (Frame-Leser, Segment-Schreiber und Remux laufen parallel).
/// </summary>
/// <param name="eventId">ID des Ereignisses.</param>
/// <param name="clipFile">Clipdatei relativ zum Ereignisordner.</param>
/// <param name="trackFile">Spurdatei relativ zum Ereignisordner.</param>
public sealed class MotionClipJob(Guid eventId, string clipFile, string trackFile)
{
    private readonly Lock _lock = new();
    private MotionEvent? _ended;
    private bool _finished;
    private long? _durationMs;
    private bool _hasTrack;

    /// <summary>ID des Ereignisses.</summary>
    public Guid EventId { get; } = eventId;

    /// <summary>Clipdatei relativ zum Ereignisordner.</summary>
    public string ClipFile { get; } = clipFile;

    /// <summary>Spurdatei relativ zum Ereignisordner.</summary>
    public string TrackFile { get; } = trackFile;

    /// <summary>Spur des erkannten Bereichs.</summary>
    public MotionTrack Track { get; } = new();

    /// <summary>Meldet das Ende des Ereignisses.</summary>
    /// <param name="ended">Abgeschlossenes Ereignis.</param>
    /// <returns>Die zu schreibende Endzeile, mit Clip, falls er schon fertig ist.</returns>
    public MotionEvent EventEnded(MotionEvent ended)
    {
        ArgumentNullException.ThrowIfNull(ended);
        lock (_lock)
        {
            _ended = ended;
            return _finished ? Attach(ended) : ended;
        }
    }

    /// <summary>Meldet den fertigen Remux.</summary>
    /// <param name="durationMs">Länge des geschriebenen Clips oder <c>null</c>, wenn er fehlgeschlagen ist.</param>
    /// <param name="hasTrack"><c>true</c>, wenn die Spurdatei geschrieben wurde.</param>
    /// <returns>
    /// Die nachzutragende Zeile, wenn das Ereignis schon beendet ist und der Clip gelang; sonst <c>null</c>
    /// (die Endzeile trägt ihn dann, oder es gibt keinen Clip).
    /// </returns>
    public MotionEvent? ClipFinished(long? durationMs, bool hasTrack)
    {
        lock (_lock)
        {
            _finished = true;
            _durationMs = durationMs;
            _hasTrack = hasTrack;
            return _ended is { } ended && durationMs is not null ? Attach(ended) : null;
        }
    }

    private MotionEvent Attach(MotionEvent motionEvent) => _durationMs is { } duration
        ? motionEvent with { ClipFile = ClipFile, TrackFile = _hasTrack ? TrackFile : null, ClipDurationMs = duration }
        : motionEvent;
}
