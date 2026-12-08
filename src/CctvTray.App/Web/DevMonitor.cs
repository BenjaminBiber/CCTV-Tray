#if DEBUG
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using CctvTray.App.Snapshots;
using CctvTray.Core.Bridge;
using CctvTray.Core.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace CctvTray.App.Web;

/// <summary>
/// Debug-Start <c>--dev-monitor</c>: zeigt <c>monitor.html</c> in einem normalen 1280×720-Fenster,
/// solange das Flyout noch nicht verdrahtet ist. Sendet nach <c>ready</c> die Kameras aus
/// <c>settings.json</c> als <c>config</c> plus <c>streams.start</c> und loggt jedes <c>tile.state</c>
/// mit der Zeit seit dem Start. Optional: <c>--dev-screenshot=&lt;datei.png&gt;</c> und
/// <c>--dev-exit-after=&lt;sekunden&gt;</c> (Screenshot kurz vor dem Beenden), <c>--dev-snapshot</c>
/// (Einzelansicht der ersten Kachel, die live wird, dann Taste <c>P</c>).
/// </summary>
public sealed class DevMonitor
{
    /// <summary>Kommandozeilenargument, das den Monitor öffnet.</summary>
    public const string Argument = "--dev-monitor";

    private const string ScreenshotPrefix = "--dev-screenshot=";
    private const string ExitAfterPrefix = "--dev-exit-after=";
    private const string SnapshotArgument = "--dev-snapshot";

    private readonly WebViewHost _host;
    private readonly StreamProxyHandler _proxy;
    private readonly SettingsStore _settings;
    private readonly SnapshotService _snapshots;
    private CoreWebView2? _core;
    private bool _snapshotRequested;
    private bool _snapshotTaken;
    private int? _noSignalChannel;
    private readonly ILogger<DevMonitor> _logger;
    private readonly Stopwatch _sinceStart = new();

    /// <summary>
    /// Erzeugt den Debug-Monitor.
    /// </summary>
    /// <param name="host">WebView-Host.</param>
    /// <param name="proxy">Stream-Proxy, dessen Whitelist die Kameras erhält.</param>
    /// <param name="settings">Konfiguration mit den Kameras.</param>
    /// <param name="snapshots">Schreibt Snapshots (<c>--dev-snapshot</c>).</param>
    /// <param name="logger">Logger.</param>
    public DevMonitor(WebViewHost host, StreamProxyHandler proxy, SettingsStore settings, SnapshotService snapshots, ILogger<DevMonitor> logger)
    {
        _host = host;
        _proxy = proxy;
        _settings = settings;
        _snapshots = snapshots;
        _logger = logger;
    }

    /// <summary>
    /// Öffnet das Fenster und verbindet die Bridge.
    /// </summary>
    /// <param name="app">Die laufende Anwendung.</param>
    /// <param name="args">Kommandozeilenargumente.</param>
    public async Task RunAsync(Application app, IReadOnlyList<string> args)
    {
        var settings = _settings.Load();
        if (_settings.IsFileInvalid)
        {
            _logger.LogWarning("dev-monitor: {Error}", _settings.LastError);
        }

        var config = ConfigMessageFactory.Create(settings);
        _proxy.Whitelist.Reset(config.Cameras.Select(camera => new Uri(camera.StreamUrl)));
        _logger.LogInformation("dev-monitor: {Count} Kameras aus {File}", config.Cameras.Count, _settings.FilePath);

        var webView = new WebView2();
        var window = new Window
        {
            Title = "CCTV Tray – Monitor (Debug)",
            Width = 1280,
            Height = 720,
            Background = System.Windows.Media.Brushes.Black,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Content = webView,
        };
        window.Closed += (_, _) => app.Shutdown(0);
        window.Show();

        try
        {
            var bridge = await _host.AttachAsync(webView, "monitor.html");
            _core = webView.CoreWebView2;
            _snapshotRequested = args.Contains(SnapshotArgument);
            bridge.Received += (_, message) => OnReceived(bridge, config, message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "dev-monitor: WebView konnte nicht gestartet werden");
            app.Shutdown(1);
            return;
        }

        if (TryGetSeconds(args, out var exitAfter))
        {
            await Task.Delay(TimeSpan.FromSeconds(exitAfter));
            var screenshot = args.FirstOrDefault(arg => arg.StartsWith(ScreenshotPrefix, StringComparison.Ordinal));
            if (screenshot is not null)
            {
                await CaptureAsync(webView.CoreWebView2, Path.GetFullPath(screenshot[ScreenshotPrefix.Length..]));
            }

            _logger.LogInformation("dev-monitor: beendet nach {Seconds} s", exitAfter);
            app.Shutdown(0);
        }
    }

    private void OnReceived(BridgeDispatcher bridge, ConfigMessage config, WebMessage message)
    {
        switch (message)
        {
            case ReadyMessage ready:
                _logger.LogInformation("dev-monitor: ready, hls.js {Version}", ready.HlsVersion);
                bridge.Send(config);
                bridge.Send(new StreamsStartMessage());
                _sinceStart.Restart();
                break;
            case TileStateMessage tile:
                _logger.LogInformation(
                    "dev-monitor: tile.state CAM {Channel:00} {State} {Reason} nach {Elapsed} ms",
                    tile.Channel, tile.State, tile.Reason ?? "", _sinceStart.ElapsedMilliseconds);
                if (tile.State == "nosignal")
                {
                    _noSignalChannel = tile.Channel;
                }

                if (_snapshotRequested && !_snapshotTaken && tile.State == "live")
                {
                    _snapshotTaken = true;
                    _ = PressSnapshotAsync(tile.Channel);
                }

                break;
            case SnapshotMessage snapshot:
                _ = SaveSnapshotAsync(bridge, config, snapshot);
                break;
        }
    }

    private async Task PressSnapshotAsync(int channel)
    {
        if (_core is null)
        {
            return;
        }

        await _core.ExecuteScriptAsync($"document.dispatchEvent(new KeyboardEvent('keydown', {{ key: '{channel}' }}))");
        await Task.Delay(TimeSpan.FromSeconds(1));
        var disabled = await _core.ExecuteScriptAsync("document.getElementById('snapshot').disabled");
        _logger.LogInformation("dev-monitor: Einzelansicht CAM {Channel:00}, Snapshot-Knopf disabled={Disabled}", channel, disabled);
        await _core.ExecuteScriptAsync("document.dispatchEvent(new KeyboardEvent('keydown', { key: 'p' }))");
        if (_noSignalChannel is { } offline)
        {
            await Task.Delay(TimeSpan.FromSeconds(1));
            await _core.ExecuteScriptAsync($"document.dispatchEvent(new KeyboardEvent('keydown', {{ key: '{offline}' }}))");
            disabled = await _core.ExecuteScriptAsync("document.getElementById('snapshot').disabled");
            _logger.LogInformation("dev-monitor: Einzelansicht CAM {Channel:00} (nosignal), Snapshot-Knopf disabled={Disabled}", offline, disabled);
        }
    }

    private async Task SaveSnapshotAsync(BridgeDispatcher bridge, ConfigMessage config, SnapshotMessage snapshot)
    {
        var name = config.Cameras.FirstOrDefault(camera => camera.Id == snapshot.CameraId)?.Name ?? "?";
        var reply = await _snapshots.SaveAsync(snapshot, name);
        _logger.LogInformation("dev-monitor: {Reply} in {Folder}", BridgeProtocol.Serialize(reply), _snapshots.Folder);
        bridge.Send(reply);
    }

    private async Task CaptureAsync(CoreWebView2 core, string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await using var file = File.Create(path);
            await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file);
            _logger.LogInformation("dev-monitor: Screenshot {Path}", path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _logger.LogError(ex, "dev-monitor: Screenshot {Path} fehlgeschlagen", path);
        }
    }

    private static bool TryGetSeconds(IReadOnlyList<string> args, out double seconds)
    {
        seconds = 0;
        var value = args.FirstOrDefault(arg => arg.StartsWith(ExitAfterPrefix, StringComparison.Ordinal));
        return value is not null
            && double.TryParse(value[ExitAfterPrefix.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds)
            && seconds > 0;
    }
}
#endif
