using System.ComponentModel;
using System.Windows;
using CctvTray.App.Web;
using CctvTray.Core.Playback;
using CctvTray.Core.Settings;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Dialog „Meine Kamera streamen…“ (contracts/ui-contract.md › Meine Kamera streamen). Schließen beendet das Senden nicht;
/// die Vorschau zeigt die eigene Sendung über <see cref="StreamPreview"/>, solange sie läuft.
/// </summary>
public partial class StreamWindow : Window
{
    private readonly StreamViewModel _viewModel;
    private readonly StreamPreview _preview;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _closing = new();

    /// <summary>Erzeugt den Dialog.</summary>
    /// <param name="viewModel">Daten des Dialogs.</param>
    /// <param name="webViewHost">Host, der die Vorschau-WebView einrichtet.</param>
    /// <param name="whitelist">Whitelist des Stream-Proxys für die Vorschau.</param>
    /// <param name="settings">Aktuelle Konfiguration (Darstellung der Vorschau).</param>
    /// <param name="logger">Logger.</param>
    public StreamWindow(StreamViewModel viewModel, WebViewHost webViewHost, ProxyWhitelist whitelist, AppSettings settings, ILogger logger)
    {
        _viewModel = viewModel;
        _logger = logger;
        DataContext = viewModel;
        InitializeComponent();
        _preview = new StreamPreview(Preview, webViewHost, whitelist, settings, logger);
        viewModel.PropertyChanged += OnViewModelChanged;
        Loaded += async (_, _) =>
        {
            try
            {
                await _viewModel.LoadAsync(_closing.Token);
                UpdatePreview();
            }
            catch (OperationCanceledException)
            {
                // Fenster wurde während des Ladens geschlossen.
            }
        };
        Closed += (_, _) =>
        {
            _closing.Cancel();
            viewModel.PropertyChanged -= OnViewModelChanged;
            _viewModel.Dispose();
            _preview.Dispose();
            _closing.Dispose();
        };
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StreamViewModel.IsLive))
        {
            UpdatePreview();
        }
    }

    private void UpdatePreview()
    {
        if (_viewModel.IsLive && _viewModel.PreviewUrl is { } url)
        {
            _preview.Start(url, "MEINE KAMERA");
        }
        else
        {
            _preview.Stop();
        }
    }

    private void OnCopyLink(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_viewModel.Link))
        {
            return;
        }

        try
        {
            Clipboard.SetText(_viewModel.Link);
            _viewModel.Message = "Link kopiert.";
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            _logger.LogWarning(ex, "Link konnte nicht in die Zwischenablage kopiert werden");
            _viewModel.Message = "Zwischenablage ist belegt – bitte erneut versuchen.";
        }
    }

    private void OnRenewLink(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(this,
            "Einen neuen Link erzeugen? Der bisherige Link funktioniert danach nicht mehr.",
            "Neuer Link", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (answer == MessageBoxResult.Yes)
        {
            _viewModel.RenewLink();
        }
    }
}
