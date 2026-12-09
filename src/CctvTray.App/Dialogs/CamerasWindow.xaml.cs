using System.Windows;
using CctvTray.App.Discovery;
using CctvTray.App.Motion;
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
    private readonly StreamDiscoveryService _discovery;
    private readonly MotionMonitorService _motion;

    /// <summary>
    /// Erzeugt den Dialog.
    /// </summary>
    /// <param name="viewModel">Daten des Dialogs.</param>
    /// <param name="webViewHost">Host für die Vorschau-WebView im Bearbeiten-Dialog.</param>
    /// <param name="whitelist">Whitelist des Stream-Proxys für die Vorschau.</param>
    /// <param name="settings">Konfiguration (Zeiten und Darstellung der Vorschau).</param>
    /// <param name="discovery">Erkennung von Streams auf Webseiten.</param>
    /// <param name="motion">Bewegungserkennung (ffmpeg vorhanden, Standbild für den Zonen-Editor).</param>
    /// <param name="logger">Logger.</param>
    public CamerasWindow(
        CamerasViewModel viewModel,
        WebViewHost webViewHost,
        ProxyWhitelist whitelist,
        SettingsStore settings,
        StreamDiscoveryService discovery,
        MotionMonitorService motion,
        ILogger logger)
    {
        _motion = motion;
        _discovery = discovery;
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

    private void OnDiscover(object sender, RoutedEventArgs e)
    {
        var viewModel = new DiscoveryViewModel(_discovery, _viewModel.CamerasExcept(-1));
        var dialog = new DiscoveryWindow(viewModel, _webViewHost, _whitelist, _settings.Current, _logger) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            foreach (var camera in viewModel.Accepted)
            {
                _viewModel.Add(camera);
            }

            _logger.LogInformation(
                "{Count} erkannte Kameras übernommen (noch nicht gespeichert): {Names}",
                viewModel.Accepted.Count, string.Join(", ", viewModel.Accepted.Select(camera => camera.Name)));
        }
        else if (dialog.ManualAddRequested)
        {
            OnAdd(sender, e);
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
        var viewModel = new CameraEditViewModel(camera, others, _motion.IsFfmpegAvailable);
        var editor = new CameraEditWindow(viewModel, _webViewHost, _whitelist, _settings.Current, _motion.Grabber, _logger) { Owner = this };
        return editor.ShowDialog() == true ? viewModel.Result : null;
    }
}
