using System.Windows;
using CctvTray.App.Web;
using CctvTray.Core.Bridge;
using CctvTray.Core.Playback;
using CctvTray.Core.Settings;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Dialog „Kamera hinzufügen/bearbeiten“ mit Live-Vorschau über <c>preview.html</c> in einer eigenen WebView
/// derselben Umgebung (contracts/ui-contract.md › Kameraverwaltung, FR-031). Der Host der Vorschau-URL wird nur
/// für die Dauer der Vorschau im Stream-Proxy freigegeben.
/// </summary>
public partial class CameraEditWindow : Window
{
    /// <summary>Seite der Vorschau relativ zu <c>wwwroot</c>.</summary>
    public const string PreviewPage = "preview.html";

    private readonly CameraEditViewModel _viewModel;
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
    /// Erzeugt den Dialog.
    /// </summary>
    /// <param name="viewModel">Daten des Dialogs.</param>
    /// <param name="webViewHost">Host, der die Vorschau-WebView einrichtet.</param>
    /// <param name="whitelist">Whitelist des Stream-Proxys für die temporäre Freigabe.</param>
    /// <param name="settings">Aktuelle Konfiguration (Zeiten und Darstellung für die Vorschau).</param>
    /// <param name="logger">Logger.</param>
    public CameraEditWindow(
        CameraEditViewModel viewModel,
        WebViewHost webViewHost,
        ProxyWhitelist whitelist,
        AppSettings settings,
        ILogger logger)
    {
        _viewModel = viewModel;
        _webViewHost = webViewHost;
        _whitelist = whitelist;
        _settings = settings;
        _logger = logger;
        DataContext = viewModel;
        InitializeComponent();
        Loaded += (_, _) =>
        {
            NameBox.Focus();
            if (CameraList.TryParseStreamUrl(_viewModel.StreamUrl, out _))
            {
                StartPreview();
            }
        };
        Closed += (_, _) =>
        {
            StopPreview();
            Preview.Dispose();
        };
    }

    private void OnPreview(object sender, RoutedEventArgs e) => StartPreview();

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (_viewModel.TrySave())
        {
            DialogResult = true;
        }
    }

    private void StartPreview()
    {
        if (!CameraList.TryParseStreamUrl(_viewModel.StreamUrl, out var uri))
        {
            _viewModel.Errors = "Die Stream-URL muss eine absolute http- oder https-Adresse sein.";
            return;
        }

        _viewModel.Errors = "";
        StopPreview();
        _lease = _whitelist.AllowTemporarily(uri);
        var name = string.IsNullOrWhiteSpace(_viewModel.Name) ? "PREVIEW" : _viewModel.Name.Trim();
        _camera = new BridgeCamera(1, _previewId, name, uri.AbsoluteUri);
        _viewModel.SetPreviewState("connecting", null);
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

    private void StopPreview()
    {
        if (_camera is not null && _pageReady)
        {
            _bridge?.Send(new StreamsStopMessage());
        }

        _camera = null;
        _lease?.Dispose();
        _lease = null;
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
            var bridge = await _webViewHost.AttachAsync(Preview, PreviewPage);
            bridge.Received += OnWebMessage;
            _bridge = bridge;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "WebView der Vorschau konnte nicht gestartet werden");
            _viewModel.PreviewStatus = "Vorschau nicht verfügbar";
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
                _viewModel.SetPreviewState(tile.State, tile.Reason);
                break;
        }
    }
}
