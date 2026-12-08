using System.ComponentModel;
using System.Windows;
using CctvTray.App.Web;
using CctvTray.Core.Playback;
using CctvTray.Core.Settings;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Dialog „Von Webseite erkennen“ (US3 Szenarien 2–4, research.md › R8): startet die Erkennung, zeigt die
/// gefundenen Streams mit Auswahl, Namen und einer kleinen Live-Vorschau der markierten Zeile.
/// Schließen bricht eine laufende Erkennung ab.
/// </summary>
public partial class DiscoveryWindow : Window
{
    private readonly DiscoveryViewModel _viewModel;
    private readonly StreamPreview _preview;
    private readonly ILogger _logger;

    /// <summary>
    /// Erzeugt den Dialog.
    /// </summary>
    /// <param name="viewModel">Daten des Dialogs.</param>
    /// <param name="webViewHost">Host der Vorschau-WebView.</param>
    /// <param name="whitelist">Whitelist des Stream-Proxys für die Vorschau.</param>
    /// <param name="settings">Aktuelle Konfiguration (Zeiten und Darstellung der Vorschau).</param>
    /// <param name="logger">Logger.</param>
    public DiscoveryWindow(
        DiscoveryViewModel viewModel,
        WebViewHost webViewHost,
        ProxyWhitelist whitelist,
        AppSettings settings,
        ILogger logger)
    {
        _viewModel = viewModel;
        _logger = logger;
        DataContext = viewModel;
        InitializeComponent();
        _preview = new StreamPreview(Preview, webViewHost, whitelist, settings, logger);
        _preview.StateChanged += (_, tile) => _viewModel.SetPreviewState(tile.State, tile.Reason);
        _preview.Unavailable += (_, _) => _viewModel.PreviewStatus = "Vorschau nicht verfügbar";
        viewModel.PropertyChanged += OnViewModelChanged;
        viewModel.Applied += (_, _) => DialogResult = true;
        viewModel.ManualAddRequested += (_, _) =>
        {
            ManualAddRequested = true;
            DialogResult = false;
        };
        Loaded += (_, _) => UrlBox.Focus();
        Closing += OnClosing;
        Closed += (_, _) => _preview.Dispose();
    }

    /// <summary>Ob der Dialog mit „Manuell hinzufügen“ geschlossen wurde.</summary>
    public bool ManualAddRequested { get; private set; }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(DiscoveryViewModel.SelectedResult))
        {
            return;
        }

        if (_viewModel.SelectedResult is { } row && Uri.TryCreate(row.StreamUrl, UriKind.Absolute, out var uri))
        {
            _preview.Start(uri, row.Name);
        }
        else
        {
            _preview.Stop();
            _viewModel.PreviewStatus = "";
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_viewModel.IsRunning)
        {
            _logger.LogInformation("Erkennungsdialog geschlossen, laufende Erkennung wird abgebrochen");
            _viewModel.StartCancelCommand.Execute(null);
        }
    }
}
