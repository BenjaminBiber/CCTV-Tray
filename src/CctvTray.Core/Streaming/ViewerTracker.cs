using System.Net;

namespace CctvTray.Core.Streaming;

/// <summary>Zählt die verschiedenen Client-Adressen, die in den letzten 15 s die Playlist abgerufen haben.</summary>
/// <param name="time">Zeitquelle.</param>
public sealed class ViewerTracker(TimeProvider time)
{
    /// <summary>Zeitfenster, in dem ein Abruf als aktiver Zuschauer zählt.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(15);

    private readonly Dictionary<IPAddress, DateTimeOffset> _lastHit = [];
    private readonly Lock _lock = new();

    /// <summary>Vermerkt einen Playlist-Abruf.</summary>
    /// <param name="address">Remote-Adresse des Clients.</param>
    public void Hit(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        lock (_lock)
        {
            _lastHit[address] = time.GetUtcNow();
        }
    }

    /// <summary>Anzahl der verschiedenen Adressen mit Abruf innerhalb des Fensters.</summary>
    public int Count
    {
        get
        {
            var cutoff = time.GetUtcNow() - Window;
            lock (_lock)
            {
                foreach (var stale in _lastHit.Where(p => p.Value <= cutoff).Select(p => p.Key).ToList())
                {
                    _lastHit.Remove(stale);
                }

                return _lastHit.Count;
            }
        }
    }

    /// <summary>Vergisst alle Zuschauer (z. B. bei Ende der Sendung).</summary>
    public void Reset()
    {
        lock (_lock)
        {
            _lastHit.Clear();
        }
    }
}
