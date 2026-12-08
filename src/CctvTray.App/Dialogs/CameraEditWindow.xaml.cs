using System.Windows;
using CctvTray.App.Web;
using CctvTray.Core.Playback;
using CctvTray.Core.Settings;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Dialog „Kamera hinzufügen/bearbeiten“ mit Live-Vorschau über <see cref="StreamPreview"/>
/// (contracts/ui-contract.md › Kameraverwaltung, FR-031).
/// </summary>
public partial class CameraEditWindow : Window
{
    private readonly CameraEditViewModel _viewModel;
    private readonly StreamPreview _preview;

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
        DataContext = viewModel;
        InitializeComponent();
        _preview = new StreamPreview(Preview, webViewHost, whitelist, settings, logger);
        _preview.StateChanged += (_, tile) => _viewModel.SetPreviewState(tile.State, tile.Reason);
        _preview.Unavailable += (_, _) => _viewModel.PreviewStatus = "Vorschau nicht verfügbar";
        Loaded += (_, _) =>
        {
            NameBox.Focus();
            if (CameraList.TryParseStreamUrl(_viewModel.StreamUrl, out _))
            {
                StartPreview();
            }
        };
        Closed += (_, _) => _preview.Dispose();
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
        _preview.Start(uri, _viewModel.Name);
    }
}
