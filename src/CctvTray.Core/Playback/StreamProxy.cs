using System.Collections.Concurrent;
using System.Net;
using CctvTray.Core.Motion;

namespace CctvTray.Core.Playback;

/// <summary>
/// Leitet Anfragen an <c>https://proxy.cctv.invalid/…</c> an die Kamera-Server weiter
/// (<c>contracts/stream-proxy.md</c>, research.md › R1). Hält einen <see cref="HttpClient"/> mit
/// eigenen Cookies pro Kamera-Host-Gruppe. Wirft bei Upstream-Fehlern nicht, sondern antwortet
/// mit <c>502</c> und <c>X-Cctv-Error</c>.
/// </summary>
public sealed class StreamProxy : IDisposable
{
    /// <summary>Zeit bis zu den Response-Headern des Upstreams.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Höchstzahl intern verfolgter Redirects.</summary>
    public const int MaxRedirects = 5;

    /// <summary>Origin der Web-Oberfläche, der die Proxy-Antworten lesen darf (CORS).</summary>
    public const string AppOrigin = "https://app.cctv.invalid";

    /// <summary>Header mit dem Kurzgrund eigener Fehlerantworten.</summary>
    public const string ErrorHeader = "X-Cctv-Error";

    /// <summary>Request-Header, mit dem der Host selbst (Segment-Fetcher) den Segment-Cache umgeht.</summary>
    public const string BypassCacheHeader = "X-Cctv-Bypass-Cache";

    private static readonly string[] ForwardedRequestHeaders = ["User-Agent", "Accept", "Range"];

    private readonly Func<HttpMessageHandler> _handlerFactory;
    private readonly TimeSpan _timeout;
    private ConcurrentDictionary<string, Lazy<HttpClient>> _clients = new(StringComparer.Ordinal);
    private int _disposed;
    private long _cacheHits;

    /// <summary>
    /// Erzeugt den Proxy mit <see cref="SocketsHttpHandler"/> (Cookies, max. 5 Redirects) und 10 s Timeout.
    /// </summary>
    /// <param name="whitelist">Erlaubte Ziel-Hosts.</param>
    public StreamProxy(ProxyWhitelist whitelist)
        : this(whitelist, CreateDefaultHandler, DefaultTimeout)
    {
    }

    /// <summary>
    /// Erzeugt den Proxy mit eigener Handler-Fabrik (für Tests).
    /// </summary>
    /// <param name="whitelist">Erlaubte Ziel-Hosts.</param>
    /// <param name="handlerFactory">Liefert je Kamera-Host-Gruppe einen neuen Handler.</param>
    /// <param name="timeout">Zeit bis zu den Response-Headern des Upstreams.</param>
    public StreamProxy(ProxyWhitelist whitelist, Func<HttpMessageHandler> handlerFactory, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(whitelist);
        ArgumentNullException.ThrowIfNull(handlerFactory);
        Whitelist = whitelist;
        _handlerFactory = handlerFactory;
        _timeout = timeout;
    }

    /// <summary>Erlaubte Ziel-Hosts.</summary>
    public ProxyWhitelist Whitelist { get; }

    /// <summary>
    /// Gemeinsamer Segment-Cache des <see cref="HlsSegmentFetcher"/>; GET-Anfragen ohne <c>Range</c>
    /// auf Nicht-Playlist-Adressen werden daraus beantwortet. <see langword="null"/> schaltet das ab.
    /// </summary>
    public SegmentCache? SegmentCache { get; init; }

    /// <summary>Anzahl der aus dem <see cref="SegmentCache"/> beantworteten Anfragen.</summary>
    public long CacheHits => Interlocked.Read(ref _cacheHits);

    /// <summary>
    /// Beantwortet eine Anfrage der WebView an eine Proxy-Adresse.
    /// </summary>
    /// <param name="method">HTTP-Methode der WebView.</param>
    /// <param name="requestUri">Angefragte Proxy-Adresse.</param>
    /// <param name="requestHeaders">Request-Header der WebView; nur <c>User-Agent</c>, <c>Accept</c> und <c>Range</c> werden weitergegeben.</param>
    /// <param name="cancellationToken">Abbruch durch den Aufrufer.</param>
    /// <returns>Die Antwort an die WebView; bei Upstream-Fehlern <c>502</c>.</returns>
    public async Task<StreamProxyResponse> SendAsync(
        string method,
        Uri requestUri,
        IReadOnlyDictionary<string, string> requestHeaders,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(requestUri);
        ArgumentNullException.ThrowIfNull(requestHeaders);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        ProxyUrl.TryParse(requestUri, out var original);
        if (string.Equals(method, "OPTIONS", StringComparison.OrdinalIgnoreCase))
        {
            return Preflight(original);
        }

        var httpMethod = string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase) ? HttpMethod.Get
            : string.Equals(method, "HEAD", StringComparison.OrdinalIgnoreCase) ? HttpMethod.Head
            : null;
        if (httpMethod is null)
        {
            return Fail(405, "Method Not Allowed", original, "method", [new("Allow", "GET, HEAD")]);
        }

        if (original is null)
        {
            return Fail(400, "Bad Request", null, "url");
        }

        if (!Whitelist.IsAllowed(original))
        {
            return Fail(403, "Forbidden", original, "host");
        }

        if (TryFromCache(httpMethod, original, requestHeaders) is { } cached)
        {
            return cached;
        }

        using var request = new HttpRequestMessage(httpMethod, original);
        foreach (var name in ForwardedRequestHeaders)
        {
            if (TryGetHeader(requestHeaders, name, out var value))
            {
                request.Headers.TryAddWithoutValidation(name, value);
            }
        }

        HttpResponseMessage response;
        try
        {
            response = await GetClient(ProxyUrl.GetAuthority(original))
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Fail(502, "Bad Gateway", original, "timeout");
        }
        catch (HttpRequestException ex)
        {
            return Fail(502, "Bad Gateway", original, ReasonFor(ex));
        }

        var finalUri = response.RequestMessage?.RequestUri;
        if (finalUri is not null && finalUri.IsAbsoluteUri && ProxyUrl.GetAuthority(finalUri) != ProxyUrl.GetAuthority(original))
        {
            Whitelist.AddHost(ProxyUrl.GetAuthority(finalUri));
        }

        var status = (int)response.StatusCode;
        if (status is >= 300 and < 400)
        {
            response.Dispose();
            return Fail(502, "Bad Gateway", original, "redirects");
        }

        var headers = new List<KeyValuePair<string, string>>();
        var content = response.Content.Headers;
        if (content.ContentType is not null)
        {
            headers.Add(new("Content-Type", content.ContentType.ToString()));
        }

        if (content.ContentLength is { } length)
        {
            headers.Add(new("Content-Length", length.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        if (content.ContentRange is not null)
        {
            headers.Add(new("Content-Range", content.ContentRange.ToString()));
        }

        if (response.Headers.AcceptRanges.Count > 0)
        {
            headers.Add(new("Accept-Ranges", string.Join(", ", response.Headers.AcceptRanges)));
        }

        AddCommonHeaders(headers);

        Stream? body = null;
        if (httpMethod == HttpMethod.Get)
        {
            body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        }
        else
        {
            response.Dispose();
        }

        return new StreamProxyResponse(status, response.ReasonPhrase ?? DefaultReason(status), headers, body, original, null);
    }

    /// <summary>
    /// Verwirft alle Clients und damit alle Cookies; die nächste Anfrage beginnt eine neue Sitzung
    /// (bei <c>streams.stop</c>). Laufende Antworten werden abgebrochen.
    /// </summary>
    public void ResetSessions()
    {
        var old = Interlocked.Exchange(ref _clients, new ConcurrentDictionary<string, Lazy<HttpClient>>(StringComparer.Ordinal));
        DisposeClients(old);
    }

    /// <summary>Gibt alle Clients frei.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            DisposeClients(_clients);
        }
    }

    private static SocketsHttpHandler CreateDefaultHandler() => new()
    {
        UseCookies = true,
        CookieContainer = new CookieContainer(),
        AllowAutoRedirect = true,
        MaxAutomaticRedirections = MaxRedirects,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    };

    private static void DisposeClients(ConcurrentDictionary<string, Lazy<HttpClient>> clients)
    {
        foreach (var lazy in clients.Values)
        {
            if (lazy.IsValueCreated)
            {
                lazy.Value.Dispose();
            }
        }
    }

    private HttpClient GetClient(string group) =>
        _clients.GetOrAdd(group, _ => new Lazy<HttpClient>(() => new HttpClient(_handlerFactory(), disposeHandler: true)
        {
            Timeout = _timeout,
        })).Value;

    private StreamProxyResponse? TryFromCache(HttpMethod method, Uri original, IReadOnlyDictionary<string, string> requestHeaders)
    {
        if (SegmentCache is not { } cache
            || method != HttpMethod.Get
            || IsPlaylist(original)
            || TryGetHeader(requestHeaders, "Range", out _)
            || TryGetHeader(requestHeaders, BypassCacheHeader, out _)
            || !cache.TryGet(original, out var segment))
        {
            return null;
        }

        Interlocked.Increment(ref _cacheHits);
        var headers = new List<KeyValuePair<string, string>>();
        if (segment.ContentType is not null)
        {
            headers.Add(new("Content-Type", segment.ContentType));
        }

        headers.Add(new("Content-Length", segment.Bytes.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        AddCommonHeaders(headers);
        return new StreamProxyResponse(200, "OK", headers, new MemoryStream(segment.Bytes.ToArray(), writable: false), original, null)
        {
            FromCache = true,
        };
    }

    private static bool IsPlaylist(Uri original) =>
        original.AbsolutePath.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase)
        || original.AbsolutePath.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase);

    private static bool TryGetHeader(IReadOnlyDictionary<string, string> headers, string name, out string value)
    {
        foreach (var (key, candidate) in headers)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
            {
                value = candidate;
                return true;
            }
        }

        value = "";
        return false;
    }

    private static string ReasonFor(HttpRequestException ex) => ex.HttpRequestError switch
    {
        HttpRequestError.NameResolutionError => "dns",
        HttpRequestError.SecureConnectionError => "tls",
        HttpRequestError.ConnectionError => "connect",
        _ => "upstream",
    };

    private static string DefaultReason(int status) =>
        Enum.GetName((HttpStatusCode)status) ?? "Status";

    private static void AddCommonHeaders(List<KeyValuePair<string, string>> headers)
    {
        headers.Add(new("Cache-Control", "no-store"));
        headers.Add(new("Access-Control-Allow-Origin", AppOrigin));
        headers.Add(new("Access-Control-Expose-Headers", "Content-Range, Accept-Ranges, " + ErrorHeader));
    }

    private static StreamProxyResponse Preflight(Uri? original)
    {
        var headers = new List<KeyValuePair<string, string>>
        {
            new("Access-Control-Allow-Methods", "GET, HEAD"),
            new("Access-Control-Allow-Headers", "Range"),
            new("Access-Control-Max-Age", "600"),
        };
        AddCommonHeaders(headers);
        return new StreamProxyResponse(204, "No Content", headers, null, original, null);
    }

    private static StreamProxyResponse Fail(
        int status,
        string reason,
        Uri? original,
        string error,
        IEnumerable<KeyValuePair<string, string>>? extra = null)
    {
        var headers = new List<KeyValuePair<string, string>> { new(ErrorHeader, error) };
        if (extra is not null)
        {
            headers.AddRange(extra);
        }

        AddCommonHeaders(headers);
        return new StreamProxyResponse(status, reason, headers, null, original, error);
    }
}
