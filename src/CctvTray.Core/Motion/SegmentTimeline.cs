namespace CctvTray.Core.Motion;

/// <summary>
/// Ordnet die Zeit im Dekoder (Frame-Nummer × <see cref="MotionFfmpegArguments.FrameInterval"/>) den Segmenten zu,
/// die seit dem letzten Dekoder-Start nach stdin geschrieben wurden. Hält die letzten <see cref="Capacity"/> Segmente
/// samt Bytes für das Ereignisbild. Threadsicher (Schreiber und Frame-Leser laufen parallel).
/// </summary>
public sealed class SegmentTimeline
{
    /// <summary>Anzahl der gehaltenen Segmente.</summary>
    public const int Capacity = 4;

    private readonly Queue<(HlsSegment Segment, TimeSpan Start, DateTimeOffset Arrived)> _entries = new();
    private readonly Lock _lock = new();
    private TimeSpan _end;

    /// <summary>Gesamtdauer aller seit dem Reset geschriebenen Segmente.</summary>
    public TimeSpan End
    {
        get
        {
            lock (_lock)
            {
                return _end;
            }
        }
    }

    /// <summary>Das zuletzt hinzugefügte Segment oder <c>null</c>.</summary>
    public HlsSegment? Latest
    {
        get
        {
            lock (_lock)
            {
                return _entries.Count == 0 ? null : _entries.Last().Segment;
            }
        }
    }

    /// <summary>Hängt ein Segment an, das gerade an den Dekoder geht.</summary>
    /// <param name="segment">Segment.</param>
    /// <param name="arrivedUtc">Zeitpunkt, an dem es geladen war.</param>
    public void Add(HlsSegment segment, DateTimeOffset arrivedUtc)
    {
        ArgumentNullException.ThrowIfNull(segment);
        lock (_lock)
        {
            _entries.Enqueue((segment, _end, arrivedUtc));
            _end += segment.Duration;
            while (_entries.Count > Capacity)
            {
                _entries.Dequeue();
            }
        }
    }

    /// <summary>Beginnt eine neue Zeitleiste (Dekoder-Neustart).</summary>
    public void Reset()
    {
        lock (_lock)
        {
            _entries.Clear();
            _end = TimeSpan.Zero;
        }
    }

    /// <summary>
    /// Findet das Segment zu einer Dekoder-Zeit. Liegt sie hinter dem Ende, gilt das letzte Segment (Offset auf
    /// dessen Dauer begrenzt); liegt sie vor dem ältesten gehaltenen, das älteste mit Offset 0.
    /// </summary>
    /// <param name="streamTime">Zeit seit dem Dekoder-Start.</param>
    /// <returns>Die Stelle oder <c>null</c>, wenn kein Segment gehalten wird.</returns>
    public SegmentPosition? Locate(TimeSpan streamTime)
    {
        lock (_lock)
        {
            if (_entries.Count == 0)
            {
                return null;
            }

            var chosen = _entries.Peek();
            foreach (var entry in _entries)
            {
                if (entry.Start <= streamTime)
                {
                    chosen = entry;
                }
            }

            var duration = chosen.Segment.Duration;
            var offset = streamTime - chosen.Start;
            offset = offset < TimeSpan.Zero ? TimeSpan.Zero : offset > duration ? duration : offset;
            var estimated = chosen.Arrived - (duration - offset);
            return new SegmentPosition(chosen.Segment, offset, chosen.Arrived, estimated);
        }
    }
}
