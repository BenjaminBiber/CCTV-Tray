using System.Windows;
using CctvTray.App.Platform;
using CctvTray.App.Tray;
using CctvTray.App.Web;
using CctvTray.Core.Bridge;
using CctvTray.Core.Placement;
using CctvTray.Core.Playback;
using CctvTray.Core.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;

namespace CctvTray.App.Flyout;

/// <summary>
/// Öffnet und schließt das Flyout an der Taskleiste des Monitors mit dem Tray-Icon und steuert den
/// Lebenszyklus der Streams (research.md › R4–R6): Öffnen startet die Streams, Schließen startet den
/// Nachlauf, nach dessen Ablauf werden die Streams gestoppt und die WebView eingefroren.
/// </summary>
public sealed class FlyoutController : IDisposable
{
    /// <summary>Wartezeit zwischen <c>streams.stop</c> und dem Einfrieren der WebView.</summary>
    private static readonly TimeSpan SuspendDelay = TimeSpan.FromSeconds(1);

    private readonly TrayIconService _tray;
    private readonly WebViewHost _webViewHost;
    private readonly StreamProxyHandler _proxy;
    private readonly SettingsStore _settings;
    private readonly ILogger<FlyoutController> _logger;
    private readonly FlyoutToggleGuard _guard;
    private readonly StreamLifecycle _lifecycle;
    private FlyoutWindow? _window;
    private nint _hwnd;
    private Task? _attach;
    private BridgeDispatcher? _bridge;
    private bool _pageReady;
    private ConfigMessage _config;

    /// <summary>
    /// Erzeugt den Controller; das Fenster entsteht beim ersten Öffnen.
    /// </summary>
    /// <param name="tray">Tray-Icon, an dessen Monitor das Flyout erscheint.</param>
    /// <param name="webViewHost">Host, der die WebView einrichtet.</param>
    /// <param name="proxy">Stream-Proxy, dessen Sitzungen bei <c>streams.stop</c> verworfen werden.</param>
    /// <param name="settings">Konfiguration (Breite, Nachlaufzeit).</param>
    /// <param name="timeProvider">Uhr für Nachlauf und Klick-Schutz.</param>
    /// <param name="logger">Logger.</param>
    public FlyoutController(
        TrayIconService tray,
        WebViewHost webViewHost,
        StreamProxyHandler proxy,
        SettingsStore settings,
        TimeProvider timeProvider,
        ILogger<FlyoutController> logger)
    {
        _tray = tray;
        _webViewHost = webViewHost;
        _proxy = proxy;
        _settings = settings;
        _logger = logger;
        _guard = new FlyoutToggleGuard(timeProvider);
        _lifecycle = new StreamLifecycle(timeProvider, () => _settings.Current.Playback.GraceSeconds);
        _lifecycle.StartStreams += OnStartStreams;
        _lifecycle.StopStreams += OnStopStreams;
        _config = BuildConfig();
        _settings.Changed += OnSettingsChanged;
    }

    /// <summary>
    /// Meldet der Web-Oberfläche, dass Netzwerk oder Rechner wieder da sind; Kacheln ohne Signal
    /// verbinden sofort neu.
    /// </summary>
    public void SendNetworkResume() => Send(new NetworkResumeMessage());

    /// <summary>Ob das Flyout gerade sichtbar ist.</summary>
    public bool IsVisible { get; private set; }

    /// <summary>Das Flyout wurde gezeigt oder versteckt.</summary>
    public event EventHandler? VisibilityChanged;

    /// <summary>Eine Kachel hat ihren Zustand gemeldet (<c>tile.state</c>).</summary>
    public event EventHandler<TileStateMessage>? TileStateChanged;

    /// <summary>Die Web-Oberfläche möchte den Einstellungsdialog (<c>settings.open</c>).</summary>
    public event EventHandler? SettingsRequested;

    /// <summary>Die Web-Oberfläche möchte die Kameraverwaltung (<c>cameras.manage</c>).</summary>
    public event EventHandler? CamerasRequested;

    /// <summary>Die Streams wurden nach dem Nachlauf gestoppt.</summary>
    public event EventHandler? StreamsStopped;

    /// <summary>
    /// Tray-Klick: schließt ein offenes Flyout, öffnet ein geschlossenes – außer es wurde gerade eben
    /// durch eben diesen Klick deaktiviert (250-ms-Schutz).
    /// </summary>
    public void Toggle()
    {
        if (IsVisible)
        {
            Hide();
            return;
        }

        if (_guard.SuppressesOpen())
        {
            _logger.LogDebug("Tray-Klick direkt nach Fokusverlust ignoriert");
            return;
        }

        Show();
    }

    /// <summary>
    /// Zeigt das Flyout in der Ecke an der Taskleiste und startet bzw. behält die Streams.
    /// </summary>
    public void Show()
    {
        var window = EnsureWindow();
        if (IsVisible)
        {
            window.Activate();
            return;
        }

        _guard.Reset();
        var icon = _tray.TryGetIconRect();
        var taskbar = AppBar.TryGetTaskbarRect();
        var monitor = MonitorInfo.FromRect(icon ?? taskbar ?? new PixelRect(0, 0, 1, 1))
            ?? throw new InvalidOperationException("Kein Monitor für das Flyout gefunden.");
        var placement = FlyoutPlacement.Compute(new PlacementInput(
            icon,
            monitor.MonitorRect,
            monitor.WorkRect,
            taskbar is { } t && Intersects(t, monitor.MonitorRect) ? t : null,
            monitor.DpiScale,
            _settings.Current.Flyout.WidthDip));

        // Vor und nach dem Anzeigen setzen: Ein Monitorwechsel mit anderem DPI lässt WPF die Größe anpassen.
        Place(placement.Rect);
        IsVisible = true;
        window.Show();
        Place(placement.Rect);

        // Kurz Topmost: holt das Fenster auch dann nach vorn, wenn Windows den Vordergrundwechsel verweigert.
        window.Topmost = true;
        window.Topmost = false;
        window.Activate();
        var foreground = NativeMethods.SetForegroundWindow(_hwnd) != 0;

        _logger.LogInformation(
            "Flyout shown at {Rect} (Ecke {Corner}) auf Monitor {Monitor}, Arbeitsfläche {Work}, DPI {Dpi:0.##}, Icon {Icon}, Vordergrund {Foreground}",
            Format(GetWindowRect()), placement.Corner.ToString(), Format(monitor.MonitorRect), Format(monitor.WorkRect),
            monitor.DpiScale, icon is { } i ? Format(i) : "nicht ermittelbar", foreground);

        _attach ??= AttachWebViewAsync(window);
        _lifecycle.FlyoutOpened();
        Send(new VisibilityMessage(true));
        VisibilityChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Blendet das Flyout aus; die Streams laufen im Nachlauf weiter.
    /// </summary>
    public void Hide() => HideCore("Anforderung");

    /// <inheritdoc />
    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _lifecycle.Dispose();
        if (_window is not null)
        {
            _window.Deactivated -= OnDeactivated;
            _window.Close();
            _window = null;
        }
    }

    private void HideCore(string reason)
    {
        if (!IsVisible || _window is null)
        {
            return;
        }

        // Vor Window.Hide zurücksetzen: Das Ausblenden löst selbst noch einmal Deactivated aus.
        IsVisible = false;
        _window.Hide();
        _logger.LogInformation("Flyout hidden ({Reason})", reason);
        Send(new VisibilityMessage(false));
        _lifecycle.FlyoutClosed();
        VisibilityChanged?.Invoke(this, EventArgs.Empty);
    }

    private FlyoutWindow EnsureWindow()
    {
        if (_window is not null)
        {
            return _window;
        }

        _window = new FlyoutWindow();
        _hwnd = _window.EnsureHandle();
        _window.Deactivated += OnDeactivated;
        return _window;
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (!IsVisible)
        {
            return;
        }

        _guard.HiddenByDeactivation();
        HideCore("Fokusverlust");
    }

    private async Task AttachWebViewAsync(FlyoutWindow window)
    {
        try
        {
            var bridge = await _webViewHost.AttachAsync(window.WebView, FlyoutWindow.StartPage);
            window.WebView.CoreWebView2.NavigationStarting += (_, _) => _pageReady = false;
            bridge.Received += OnWebMessage;
            _bridge = bridge;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "WebView des Flyouts konnte nicht gestartet werden");
        }
    }

    private void OnWebMessage(object? sender, WebMessage message)
    {
        switch (message)
        {
            case ReadyMessage:
                _pageReady = true;
                _logger.LogInformation("Flyout-Seite bereit");
                Send(_config);
                Send(new VisibilityMessage(IsVisible));
                if (_lifecycle.State != StreamLifecycleState.Stopped)
                {
                    Send(new StreamsStartMessage());
                }

                break;
            case FlyoutCloseMessage:
                HideCore("Esc");
                break;
            case TileStateMessage tile:
                var name = _config.Cameras.FirstOrDefault(camera => camera.Channel == tile.Channel)?.Name ?? "?";
                _logger.LogInformation(
                    "tile.state channel={Channel} camera={Name} state={State} reason={Reason}",
                    tile.Channel, name, tile.State, tile.Reason ?? "");
                TileStateChanged?.Invoke(this, tile);
                break;
            case SettingsOpenMessage:
                SettingsRequested?.Invoke(this, EventArgs.Empty);
                break;
            case CamerasManageMessage:
                CamerasRequested?.Invoke(this, EventArgs.Empty);
                break;
        }
    }

    private ConfigMessage BuildConfig()
    {
        var config = ConfigMessageFactory.Create(_settings.Current);
        _proxy.Whitelist.Reset(config.Cameras.Select(camera => new Uri(camera.StreamUrl)));
        return config;
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() => OnSettingsChanged(sender, e));
            return;
        }

        _config = BuildConfig();
        _logger.LogInformation("Konfiguration geändert: {Count} Kameras im Raster", _config.Cameras.Count);
        Send(_config);
    }

    private void OnStartStreams(object? sender, EventArgs e)
    {
        var core = _window?.WebView.CoreWebView2;
        if (core is { IsSuspended: true })
        {
            core.Resume();
            _logger.LogInformation("WebView fortgesetzt (Resume)");
        }

        Send(new StreamsStartMessage());
    }

    private void OnStopStreams(object? sender, EventArgs e) =>
        // Der Nachlauf-Timer läuft auf dem Threadpool.
        Application.Current?.Dispatcher.BeginInvoke(() => _ = StopStreamsAsync());

    private async Task StopStreamsAsync()
    {
        if (_lifecycle.State != StreamLifecycleState.Stopped)
        {
            return;
        }

        Send(new StreamsStopMessage());
        _proxy.ResetSessions();
        StreamsStopped?.Invoke(this, EventArgs.Empty);

        await Task.Delay(SuspendDelay);
        var core = _window?.WebView.CoreWebView2;
        if (core is null || IsVisible || _lifecycle.State != StreamLifecycleState.Stopped)
        {
            return;
        }

        try
        {
            var suspended = await core.TrySuspendAsync();
            _logger.LogInformation("TrySuspendAsync: {Result}", suspended ? "eingefroren" : "abgelehnt");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            _logger.LogWarning(ex, "TrySuspendAsync fehlgeschlagen");
        }
    }

    private void Send(HostMessage message)
    {
        var json = BridgeProtocol.Serialize(message);
        if (_bridge is null || !_pageReady)
        {
            _logger.LogDebug("Bridge → {Message} zurückgestellt, Seite noch nicht bereit", json);
            return;
        }

        _logger.LogInformation("Bridge → {Message}", json);
        _bridge.Send(message);
    }

    private void Place(PixelRect rect) =>
        NativeMethods.SetWindowPos(
            _hwnd, 0, rect.Left, rect.Top, rect.Width, rect.Height,
            NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate);

    private unsafe PixelRect GetWindowRect()
    {
        NativeMethods.Rect rect;
        return NativeMethods.GetWindowRect(_hwnd, &rect) != 0 ? MonitorInfo.FromNative(rect) : default;
    }

    private static bool Intersects(PixelRect a, PixelRect b) =>
        a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    private static string Format(PixelRect r) => $"({r.Left},{r.Top})-({r.Right},{r.Bottom}) {r.Width}×{r.Height}";
}
