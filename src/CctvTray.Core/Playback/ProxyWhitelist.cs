namespace CctvTray.Core.Playback;

/// <summary>
/// Hosts (mit Port), zu denen der Stream-Proxy Anfragen weiterleiten darf. Threadsicher.
/// </summary>
/// <remarks>
/// Die Whitelist kennt keine Pfade. Sie enthält die Hosts der Kameras, per Redirect oder
/// Playlist erreichte Hosts und temporäre Freigaben für Vorschau-Sitzungen.
/// </remarks>
public sealed class ProxyWhitelist
{
    private readonly Lock _gate = new();
    private readonly HashSet<string> _hosts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _temporary = new(StringComparer.Ordinal);

    /// <summary>
    /// Baut die Whitelist aus den URLs der Kameras neu auf. Bisher per <see cref="AddHost"/>
    /// ergänzte Hosts entfallen; laufende temporäre Freigaben bleiben bestehen.
    /// </summary>
    /// <param name="cameraUrls">Stream-URLs der aktivierten Kameras.</param>
    public void Reset(IEnumerable<Uri> cameraUrls)
    {
        ArgumentNullException.ThrowIfNull(cameraUrls);
        var authorities = cameraUrls.Select(ProxyUrl.GetAuthority).ToList();

        lock (_gate)
        {
            _hosts.Clear();
            _hosts.UnionWith(authorities);
        }
    }

    /// <summary>
    /// Fügt einen Host hinzu, der beim Abspielen erreicht wurde (Redirect oder absolute Playlist-URL).
    /// </summary>
    /// <param name="authority">Host mit Port, etwa <c>cdn.example.net</c> oder <c>192.168.1.20:8888</c>.</param>
    public void AddHost(string authority)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(authority);
        var key = Normalize(authority);

        lock (_gate)
        {
            _hosts.Add(key);
        }
    }

    /// <summary>
    /// Gibt den Host einer URL frei, bis der zurückgegebene Wert freigegeben wird
    /// (Vorschau-Sitzungen im Kameradialog).
    /// </summary>
    /// <param name="url">Stream-URL, deren Host freigegeben wird.</param>
    /// <returns>Beendet die Freigabe beim <see cref="IDisposable.Dispose"/>; mehrfaches Freigeben ist wirkungslos.</returns>
    public IDisposable AllowTemporarily(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        var key = ProxyUrl.GetAuthority(url);

        lock (_gate)
        {
            _temporary[key] = _temporary.GetValueOrDefault(key) + 1;
        }

        return new Lease(this, key);
    }

    /// <summary>
    /// Prüft, ob der Host der URL erlaubt ist.
    /// </summary>
    /// <param name="original">Original-URL (nicht die Proxy-Adresse).</param>
    public bool IsAllowed(Uri original)
    {
        ArgumentNullException.ThrowIfNull(original);
        if (!original.IsAbsoluteUri)
        {
            return false;
        }

        var key = ProxyUrl.GetAuthority(original);
        lock (_gate)
        {
            return _hosts.Contains(key) || _temporary.ContainsKey(key);
        }
    }

    private static string Normalize(string authority) => authority.Trim().ToLowerInvariant();

    private void Release(string key)
    {
        lock (_gate)
        {
            if (!_temporary.TryGetValue(key, out var count))
            {
                return;
            }

            if (count <= 1)
            {
                _temporary.Remove(key);
            }
            else
            {
                _temporary[key] = count - 1;
            }
        }
    }

    private sealed class Lease(ProxyWhitelist owner, string key) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                owner.Release(key);
            }
        }
    }
}
