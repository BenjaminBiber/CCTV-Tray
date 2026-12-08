namespace CctvTray.Core.Motion;

/// <summary>
/// Gemeinsamer Cache für HLS-Segmente (Original-URL → Bytes), den der <see cref="HlsSegmentFetcher"/>
/// füllt und der Proxy der WebView liest. Einträge leben 30 s, insgesamt höchstens 64 MB, verdrängt
/// wird der am längsten nicht benutzte Eintrag (LRU). Thread-sicher.
/// </summary>
public sealed class SegmentCache
{
    /// <summary>Standard-Lebensdauer eines Eintrags.</summary>
    public static readonly TimeSpan DefaultTtl = TimeSpan.FromSeconds(30);

    /// <summary>Standard-Obergrenze in Bytes.</summary>
    public const long DefaultMaxBytes = 64L * 1024 * 1024;

    private readonly TimeProvider _time;
    private readonly TimeSpan _ttl;
    private readonly long _maxBytes;
    private readonly Dictionary<string, LinkedListNode<Entry>> _map = new(StringComparer.Ordinal);
    private readonly LinkedList<Entry> _lru = new();
    private readonly Lock _lock = new();
    private long _bytes;

    /// <summary>Erzeugt den Cache mit 30 s TTL und 64 MB.</summary>
    /// <param name="time">Zeitquelle.</param>
    public SegmentCache(TimeProvider time)
        : this(time, DefaultTtl, DefaultMaxBytes)
    {
    }

    /// <summary>Erzeugt den Cache mit eigenen Grenzen.</summary>
    /// <param name="time">Zeitquelle.</param>
    /// <param name="ttl">Lebensdauer eines Eintrags.</param>
    /// <param name="maxBytes">Obergrenze aller Einträge in Bytes.</param>
    public SegmentCache(TimeProvider time, TimeSpan ttl, long maxBytes)
    {
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
        _ttl = ttl;
        _maxBytes = maxBytes;
    }

    /// <summary>Summe der Bytes aller Einträge.</summary>
    public long Size
    {
        get
        {
            lock (_lock)
            {
                return _bytes;
            }
        }
    }

    /// <summary>Legt ein Segment ab oder ersetzt es; zu große Segmente werden nicht abgelegt.</summary>
    /// <param name="uri">Original-Adresse.</param>
    /// <param name="bytes">Inhalt.</param>
    /// <param name="contentType">Content-Type der Upstream-Antwort.</param>
    public void Put(Uri uri, ReadOnlyMemory<byte> bytes, string? contentType)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (bytes.Length > _maxBytes)
        {
            return;
        }

        var key = uri.AbsoluteUri;
        lock (_lock)
        {
            if (_map.Remove(key, out var old))
            {
                RemoveNode(old);
            }

            var node = _lru.AddFirst(new Entry(key, new CachedSegment(bytes, contentType), _time.GetUtcNow() + _ttl));
            _map[key] = node;
            _bytes += bytes.Length;
            while (_bytes > _maxBytes && _lru.Last is { } last)
            {
                _map.Remove(last.Value.Key);
                RemoveNode(last);
            }
        }
    }

    /// <summary>Sucht ein nicht abgelaufenes Segment und markiert es als zuletzt benutzt.</summary>
    /// <param name="uri">Original-Adresse.</param>
    /// <param name="segment">Der Eintrag bei Erfolg.</param>
    /// <returns><see langword="true"/> bei einem Treffer.</returns>
    public bool TryGet(Uri uri, out CachedSegment segment)
    {
        ArgumentNullException.ThrowIfNull(uri);
        var key = uri.AbsoluteUri;
        lock (_lock)
        {
            if (_map.TryGetValue(key, out var node))
            {
                if (node.Value.Expires > _time.GetUtcNow())
                {
                    _lru.Remove(node);
                    _lru.AddFirst(node);
                    segment = node.Value.Segment;
                    return true;
                }

                _map.Remove(key);
                RemoveNode(node);
            }
        }

        segment = null!;
        return false;
    }

    private void RemoveNode(LinkedListNode<Entry> node)
    {
        _lru.Remove(node);
        _bytes -= node.Value.Segment.Bytes.Length;
    }

    private sealed record Entry(string Key, CachedSegment Segment, DateTimeOffset Expires);
}
