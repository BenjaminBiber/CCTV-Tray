using System.Windows;
using CctvTray.App.Web;
using CctvTray.Core.Playback;
using CctvTray.Core.Settings;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Dialogs;

/// <summary>Dialog „Kameras verwalten“ (contracts/ui-contract.md › Kontextmenü „Kameras verwalten…“).</summary>
public partial class CamerasWindow : Window
{
    private readonly CamerasViewModel _viewModel;
    private readonly WebViewHost _webViewHost;
    private readonly ProxyWhitelist _whitelist;
    private readonly SettingsStore _settings;
    private readonly ILogger _logger;

    /// <summary>
    /// Erzeugt den Dialog.
    /// </summary>
    /// <param name="viewModel">Daten des Dialogs.</param>
    /// <param name="webViewHost">Host für die Vorschau-WebView im Bearbeiten-Dialog.</param>
    /// <param name="whitelist">Whitelist des Stream-Proxys für die Vorschau.</param>
    /// <param name="settings">Konfiguration (Zeiten und Darstellung der Vorschau).</param>
    /// <param name="logger">Logger.</param>
    public CamerasWindow(
        CamerasViewModel viewModel,
        WebViewHost webViewHost,
        ProxyWhitelist whitelist,
        SettingsStore settings,
        ILogger logger)
    {
        _viewModel = viewModel;
        _webViewHost = webViewHost;
        _whitelist = whitelist;
        _settings = settings;
        _logger = logger;
        DataContext = viewModel;
        InitializeComponent();
        viewModel.Saved += (_, _) => Close();
    }

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        if (ShowEditor(null, _viewModel.CamerasExcept(-1)) is { } camera)
        {
            _viewModel.Add(camera);
            _logger.LogInformation("Kamera {Name} hinzugefügt (noch nicht gespeichert)", camera.Name);
        }
    }

    private void OnEdit(object sender, RoutedEventArgs e)
    {
        var index = _viewModel.SelectedIndex;
        if (_viewModel.IsLocked || index < 0 || index >= _viewModel.Rows.Count)
        {
            return;
        }

        if (ShowEditor(_viewModel.Rows[index].ToCamera(), _viewModel.CamerasExcept(index)) is { } camera)
        {
            _viewModel.Replace(index, camera);
        }
    }

    private Camera? ShowEditor(Camera? camera, IReadOnlyList<Camera> others)
    {
        var viewModel = new CameraEditViewModel(camera, others);
        var editor = new CameraEditWindow(viewModel, _webViewHost, _whitelist, _settings.Current, _logger) { Owner = this };
        return editor.ShowDialog() == true ? viewModel.Result : null;
    }
}
