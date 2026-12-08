using CctvTray.App.Web;
using CctvTray.Core.Bridge;
using CctvTray.Core.Playback;
using CctvTray.Core.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Wpf;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Live-Vorschau eines Streams über <c>preview.html</c> in einer WebView der gemeinsamen Umgebung
/// (FR-031, research.md › R8). Der Host der Vorschau-URL wird nur für die Dauer der Vorschau im Stream-Proxy
/// freigegeben. Wird von Kameradialog und Erkennungsdialog benutzt.
/// </summary>
public sealed class StreamPreview : IDisposable
{
    /// <summary>Seite der Vorschau relativ zu <c>wwwroot</c>.</summary>
    public const string PreviewPage = "preview.html";

    private readonly WebView2 _control;
    private readonly WebViewHost _webViewHost;
    private readonly ProxyWhitelist _whitelist;
    private readonly AppSettings _settings;
    private readonly ILogger _logger;
    private readonly Guid _previewId = Guid.NewGuid();
    private BridgeDispatcher? _bridge;
    private Task? _attach;
    private bool _pageReady;
    private IDisposable? _lease;
    private BridgeCamera? _camera;

    /// <summary>
    /// Erzeugt die Vorschau.
    /// </summary>
    /// <param name="control">WebView im Dialog.</param>
    /// <param name="webViewHost">Host, der die WebView einrichtet.</param>
    /// <param name="whitelist">Whitelist des Stream-Proxys für die temporäre Freigabe.</param>
    /// <param name="settings">Aktuelle Konfiguration (Zeiten und Darstellung).</param>
    /// <param name="logger">Logger.</param>
    public StreamPreview(WebView2 control, WebViewHost webViewHost, ProxyWhitelist whitelist, AppSettings settings, ILogger logger)
    {
        _control = control;
        _webViewHost = webViewHost;
        _whitelist = whitelist;
        _settings = settings;
        _logger = logger;
    }

    /// <summary>Zustand der Vorschau-Kachel (<c>connecting</c>, <c>live</c>, <c>nosignal</c>) mit Grund.</summary>
    public event EventHandler<TileStateMessage>? StateChanged;

    /// <summary>Die WebView ließ sich nicht starten.</summary>
    public event EventHandler? Unavailable;

    /// <summary>
    /// Startet die Vorschau für eine Adresse; eine laufende Vorschau wird ersetzt.
    /// </summary>
    /// <param name="uri">Stream-URL.</param>
    /// <param name="name">Name für die Kachel.</param>
    public void Start(Uri uri, string name)
    {
        ArgumentNullException.ThrowIfNull(uri);
        Stop();
        _lease = _whitelist.AllowTemporarily(uri);
        _camera = new BridgeCamera(1, _previewId, string.IsNullOrWhiteSpace(name) ? "PREVIEW" : name.Trim(), uri.AbsoluteUri);
        StateChanged?.Invoke(this, new TileStateMessage(1, _previewId, "connecting", null));
        _logger.LogInformation("Vorschau startet für {Url}", uri.AbsoluteUri);
        if (_pageReady)
        {
            SendCamera();
        }
        else
        {
            _attach ??= AttachAsync();
        }
    }

    /// <summary>Hält die Vorschau an und nimmt die Freigabe zurück.</summary>
    public void Stop()
    {
        if (_camera is not null && _pageReady)
        {
            _bridge?.Send(new StreamsStopMessage());
        }

        _camera = null;
        _lease?.Dispose();
        _lease = null;
    }

    /// <summary>Hält die Vorschau an und gibt die WebView frei.</summary>
    public void Dispose()
    {
        Stop();
        _control.Dispose();
    }

    private void SendCamera()
    {
        if (_bridge is null || _camera is null)
        {
            return;
        }

        _bridge.Send(new ConfigMessage([_camera], _settings.Appearance, _settings.Playback));
        _bridge.Send(new StreamsStartMessage());
    }

    private async Task AttachAsync()
    {
        try
        {
            var bridge = await _webViewHost.AttachAsync(_control, PreviewPage);
            bridge.Received += OnWebMessage;
            _bridge = bridge;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "WebView der Vorschau konnte nicht gestartet werden");
            Unavailable?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnWebMessage(object? sender, WebMessage message)
    {
        switch (message)
        {
            case ReadyMessage:
                _pageReady = true;
                SendCamera();
                break;
            case TileStateMessage tile when _camera is not null && tile.CameraId == _previewId:
                _logger.LogInformation(
                    "preview tile.state url={Url} state={State} reason={Reason}", _camera.StreamUrl, tile.State, tile.Reason ?? "");
                StateChanged?.Invoke(this, tile);
                break;
        }
    }
}
