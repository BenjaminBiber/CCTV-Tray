#if DEBUG
using System.Windows;
using System.Windows.Threading;
using CctvTray.Core.Bridge;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Wpf;

namespace CctvTray.App.Web;

/// <summary>
/// Debug-Prüfung <c>--dev-proxy-check</c>: öffnet <c>dev/proxy-check.html</c> in einem
/// unsichtbaren Fenster, schreibt die Ergebnisse ins Log und beendet die App
/// (Exit-Code 0 = bestanden, 1 = nicht bestanden, 2 = Zeitüberschreitung).
/// </summary>
public sealed class DevProxyCheck
{
    /// <summary>Kommandozeilenargument, das die Prüfung startet.</summary>
    public const string Argument = "--dev-proxy-check";

    private static readonly Uri Camera = new("https://hofkamera.weidezaun.net/hls/cam1/index.m3u8");
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private readonly WebViewHost _host;
    private readonly StreamProxyHandler _proxy;
    private readonly ILogger<DevProxyCheck> _logger;

    /// <summary>
    /// Erzeugt die Prüfung.
    /// </summary>
    /// <param name="host">WebView-Host.</param>
    /// <param name="proxy">Stream-Proxy, dessen Whitelist die Testkamera erhält.</param>
    /// <param name="logger">Logger.</param>
    public DevProxyCheck(WebViewHost host, StreamProxyHandler proxy, ILogger<DevProxyCheck> logger)
    {
        _host = host;
        _proxy = proxy;
        _logger = logger;
    }

    /// <summary>
    /// Führt die Prüfung aus und beendet danach die Anwendung.
    /// </summary>
    /// <param name="app">Die laufende Anwendung.</param>
    public async Task RunAsync(Application app)
    {
        _logger.LogInformation("proxy-check: Start, Whitelist = {Camera}", Camera.Authority);
        _proxy.Whitelist.Reset([Camera]);

        var webView = new WebView2();
        var window = new Window
        {
            Title = "CCTV Tray – Proxy-Prüfung",
            Width = 640,
            Height = 480,
            Left = -10_000,
            Top = -10_000,
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false,
            ShowActivated = false,
            Content = webView,
        };
        window.Show();

        var timer = new DispatcherTimer { Interval = Timeout };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            _logger.LogError("proxy-check: Zeitüberschreitung nach {Seconds} s", Timeout.TotalSeconds);
            app.Shutdown(2);
        };
        timer.Start();

        try
        {
            var bridge = await _host.AttachAsync(webView, "dev/proxy-check.html");
            bridge.Received += (_, message) =>
            {
                if (message is LogMessage log && log.Message.StartsWith("proxy-check: done", StringComparison.Ordinal))
                {
                    timer.Stop();
                    var passed = log.Message.EndsWith("passed=true", StringComparison.Ordinal);
                    _logger.LogInformation("proxy-check: beendet, bestanden = {Passed}", passed);
                    app.Shutdown(passed ? 0 : 1);
                }
            };
        }
        catch (Exception ex)
        {
            timer.Stop();
            _logger.LogError(ex, "proxy-check: WebView konnte nicht gestartet werden");
            app.Shutdown(1);
        }
    }
}
#endif
