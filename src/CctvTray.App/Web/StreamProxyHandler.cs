using CctvTray.Core.Playback;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;

namespace CctvTray.App.Web;

/// <summary>
/// Beantwortet Anfragen der WebView an <c>https://proxy.cctv.invalid/*</c> über den
/// <see cref="StreamProxy"/> (<c>contracts/stream-proxy.md</c>, research.md › R1).
/// </summary>
public sealed class StreamProxyHandler
{
    private readonly StreamProxy _proxy;
    private readonly ILogger<StreamProxyHandler> _logger;

    /// <summary>
    /// Erzeugt den Handler.
    /// </summary>
    /// <param name="proxy">Weiterleitung an die Kamera-Server.</param>
    /// <param name="logger">Logger.</param>
    public StreamProxyHandler(StreamProxy proxy, ILogger<StreamProxyHandler> logger)
    {
        _proxy = proxy;
        _logger = logger;
    }

    /// <summary>Erlaubte Ziel-Hosts; wird bei jeder Konfigurationsänderung neu aufgebaut.</summary>
    public ProxyWhitelist Whitelist => _proxy.Whitelist;

    /// <summary>
    /// Registriert den Filter für Proxy-Adressen (alle Ressourcenarten und Quellen) an einer WebView.
    /// </summary>
    /// <param name="core">Die WebView.</param>
    public void Register(CoreWebView2 core)
    {
        ArgumentNullException.ThrowIfNull(core);
        core.AddWebResourceRequestedFilter(
            ProxyUrl.ProxyOrigin + "/*",
            CoreWebView2WebResourceContext.All,
            CoreWebView2WebResourceRequestSourceKinds.All);
        core.WebResourceRequested += (_, e) => OnWebResourceRequested(core, e);
    }

    /// <summary>
    /// Verwirft alle Cookies und Verbindungen der Kameras (bei <c>streams.stop</c>).
    /// </summary>
    public void ResetSessions()
    {
        _proxy.ResetSessions();
        _logger.LogDebug("Proxy-Sitzungen verworfen");
    }

    private async void OnWebResourceRequested(CoreWebView2 core, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var deferral = e.GetDeferral();
        var uri = e.Request.Uri;
        try
        {
            if (!Uri.TryCreate(uri, UriKind.Absolute, out var requestUri))
            {
                e.Response = core.Environment.CreateWebResourceResponse(null, 400, "Bad Request", "");
                return;
            }

            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var header in e.Request.Headers)
            {
                headers[header.Key] = header.Value;
            }

            var response = await _proxy.SendAsync(e.Request.Method, requestUri, headers);
            Log(e.Request.Method, response, uri);
            e.Response = core.Environment.CreateWebResourceResponse(
                response.Content, response.StatusCode, response.ReasonPhrase, response.HeadersText);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Proxy-Anfrage {Uri} fehlgeschlagen", uri);
            try
            {
                e.Response = core.Environment.CreateWebResourceResponse(
                    null, 502, "Bad Gateway", $"{StreamProxy.ErrorHeader}: internal\r\nCache-Control: no-store\r\nAccess-Control-Allow-Origin: {StreamProxy.AppOrigin}");
            }
            catch (Exception inner)
            {
                _logger.LogDebug(inner, "Fehlerantwort für {Uri} nicht gesetzt", uri);
            }
        }
        finally
        {
            deferral.Complete();
        }
    }

    private void Log(string method, StreamProxyResponse response, string uri)
    {
        var target = response.Original?.ToString() ?? uri;
        if (response.FromCache)
        {
            _logger.LogDebug("Proxy: proxy cache hit #{Hits} für {Method} {Target}", _proxy.CacheHits, method, target);
            return;
        }

        switch (response.StatusCode)
        {
            case 403:
                _logger.LogWarning("Proxy: Host nicht freigegeben, 403 für {Method} {Target}", method, target);
                break;
            case 502 when response.Error is not null:
                _logger.LogWarning("Proxy: Upstream-Fehler {Error}, 502 für {Method} {Target}", response.Error, method, target);
                break;
            default:
                var level = response.Error is null ? LogLevel.Debug : LogLevel.Warning;
                _logger.Log(level, "Proxy: {Status} für {Method} {Target}{Error}",
                    response.StatusCode, method, target, response.Error is null ? "" : $" ({response.Error})");
                break;
        }
    }
}
