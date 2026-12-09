using System.Windows;
using System.Windows.Threading;
using CctvTray.App.Dialogs;
using CctvTray.App.Discovery;
using CctvTray.App.Flyout;
using CctvTray.App.Motion;
using CctvTray.App.Platform;
using CctvTray.App.Streaming;
using CctvTray.App.Tray;
using CctvTray.App.Updates;
using CctvTray.Core.Playback;
using CctvTray.Core.Settings;
using CctvTray.Core.Streaming;
using CctvTray.App.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CctvTray.App;

/// <summary>
/// WPF-Anwendung ohne Hauptfenster; lebt im Infobereich der Taskleiste.
/// </summary>
public partial class App : Application
{
    /// <summary>Kommandozeilenargument, das das Flyout direkt nach dem Start öffnet.</summary>
    public const string ShowArgument = "--show";

#if DEBUG
    /// <summary>Debug-Argument: simuliert 10 s nach dem Start ein Netzwerk-/Standby-Ende.</summary>
    public const string DevResumeArgument = "--dev-resume";
#endif

    private readonly ILogger<App> _logger;
    private readonly TrayIconService _tray;
    private readonly FlyoutController _flyout;
    private readonly SettingsStore _settings;
    private readonly PowerEvents _powerEvents;
    private readonly IServiceProvider _services;
    private readonly HotkeyService _hotkeys;
    private readonly AutostartService _autostart;
    private readonly SingleInstance _singleInstance;
    private readonly UpdateService _updates;
    private readonly LiveCounter _live = new();
    private StreamSessionService? _stream;
    private DevServeFolder? _devServeFolder;
    private bool _streamLive;
    private bool _hotkeyRegistered;
    private bool _hotkeyConflictNotified;
    private SettingsWindow? _settingsWindow;
    private AboutWindow? _aboutWindow;
    private MotionEventsWindow? _motionEventsWindow;
    private StreamWindow? _streamWindow;
#if DEBUG
    private bool _devReopen;
    private readonly HashSet<string> _devReopened = [];
#endif
    private CamerasWindow? _camerasWindow;

    /// <summary>
    /// Erzeugt die Anwendung mit ihren Diensten.
    /// </summary>
    /// <param name="logger">Logger der Anwendung.</param>
    /// <param name="tray">Tray-Icon-Dienst.</param>
    /// <param name="flyout">Flyout, das der Tray-Linksklick umschaltet.</param>
    /// <param name="settings">Konfiguration, die beim Start geladen wird.</param>
    /// <param name="powerEvents">Beobachter für Standby- und Netzwerk-Ende.</param>
    /// <param name="hotkeys">Globaler Hotkey.</param>
    /// <param name="autostart">Autostart-Eintrag in der Registry.</param>
    /// <param name="singleInstance">Sperre der ersten Instanz, über die weitere Starts <c>show</c> schicken.</param>
    /// <param name="updates">Velopack-Updates.</param>
    /// <param name="services">Dienste für später erzeugte Fenster und Prüfungen.</param>
    public App(
        ILogger<App> logger,
        TrayIconService tray,
        FlyoutController flyout,
        SettingsStore settings,
        PowerEvents powerEvents,
        HotkeyService hotkeys,
        AutostartService autostart,
        SingleInstance singleInstance,
        UpdateService updates,
        IServiceProvider services)
    {
        _hotkeys = hotkeys;
        _autostart = autostart;
        _singleInstance = singleInstance;
        _updates = updates;
        _logger = logger;
        _tray = tray;
        _flyout = flyout;
        _settings = settings;
        _powerEvents = powerEvents;
        _services = services;
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += OnDispatcherUnhandledException;
    }

    /// <summary>
    /// Zeigt das Tray-Icon und richtet „Beenden“ ein.
    /// </summary>
    /// <param name="e">Startargumente.</param>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var menu = new TrayMenu(() => _autostart.IsEnabled, () => _settings.Current.Appearance);
        menu.OpenRequested += (_, _) => _flyout.Show();
        menu.CamerasRequested += (_, _) => OpenCameras();
        menu.AppearanceChanged += (_, appearance) => SaveAppearance(appearance);
        menu.StreamRequested += (_, _) => OpenStream();
        menu.StopStreamRequested += (_, _) => _ = StopStreamAsync();
        menu.CopyLinkRequested += (_, _) => CopyStreamLink();
        menu.SettingsRequested += (_, _) => OpenSettings();
        menu.AutostartToggled += (_, enabled) => SetAutostart(enabled);
        menu.IsMotionEnabled = () => _settings.Current.Motion.Enabled;
        menu.MotionToggled += (_, enabled) => SaveMotionEnabled(enabled);
        menu.MotionEventsRequested += (_, _) => OpenMotionEvents();
        menu.OpenConfigRequested += (_, _) => OpenConfigFile();
        menu.ReloadConfigRequested += (_, _) => ReloadConfig();
        menu.UpdatesRequested += (_, _) => _ = _updates.CheckAsync(manual: true);
        menu.AboutRequested += (_, _) => OpenAbout();
        menu.ExitRequested += (_, _) => Shutdown(0);
        _logger.LogInformation("Kontextmenü: {Items}", string.Join(" | ", menu.Headers));
        _tray.LeftClicked += (_, _) => _flyout.Toggle();
        _tray.Show(menu);

        _stream = _services.GetRequiredService<StreamSessionService>();
        _stream.StateChanged += (_, e) => Dispatcher.BeginInvoke(() => OnStreamStateChanged(menu, e));
        _stream.ViewersChanged += (_, _) => Dispatcher.BeginInvoke(() => OnStreamViewersChanged(menu));

        _flyout.SettingsRequested += (_, _) => OpenSettings();
        _flyout.CamerasRequested += (_, _) => OpenCameras();
        _flyout.TileStateChanged += (_, tile) =>
        {
            if (_live.Update(tile.CameraId, tile.State))
            {
                UpdateToolTip();
            }
        };
        _flyout.StreamsStopped += (_, _) =>
        {
            _live.Clear();
            UpdateToolTip();
        };
        _settings.Changed += (_, _) => Dispatcher.BeginInvoke(OnSettingsChanged);

        _hotkeys.Pressed += (_, _) => _flyout.Toggle();
        _singleInstance.ShowRequested += (_, _) => Dispatcher.BeginInvoke(_flyout.Show);
        _singleInstance.DevMessageReceived += (_, message) => Dispatcher.BeginInvoke(() => OnDevMessage(message));
        _singleInstance.Listen(_logger);

        if (DevMode.IsEnabled)
        {
            // Vor dem ersten Laden: Das Laden startet die Bewegungserkennung.
            StartDevMotion(e.Args);
        }

        _services.GetRequiredService<MotionViewCoordinator>().Start();
        LoadConfig(notifyOnSuccess: false);
        _powerEvents.Start();
        _ = _updates.CheckOnStartupAsync();

        if (e.Args.Contains(ShowArgument))
        {
            Dispatcher.BeginInvoke(_flyout.Show, DispatcherPriority.ApplicationIdle);
        }

        if (DevMode.IsEnabled)
        {
            StartDevStream(e.Args);
        }

#if DEBUG
        if (e.Args.Contains(DevResumeArgument))
        {
            _ = SimulateResumeAsync();
        }

        if (e.Args.Contains("--dev-autostart-on"))
        {
            SetAutostart(true);
            _logger.LogInformation("Autostart-Prüfung: IsEnabled={Enabled}", _autostart.IsEnabled);
        }

        if (e.Args.Contains("--dev-autostart-off"))
        {
            SetAutostart(false);
            _logger.LogInformation("Autostart-Prüfung: IsEnabled={Enabled}", _autostart.IsEnabled);
        }

        if (e.Args.Contains("--dev-cameras"))
        {
            // Für das UI-Automation-Prüfskript: Kameraverwaltung ohne Tray-Rechtsklick öffnen.
            Dispatcher.BeginInvoke(OpenCameras, DispatcherPriority.ApplicationIdle);
        }

        if (Array.IndexOf(e.Args, "--dev-zone-drag") is var zoneDrag and >= 0 && zoneDrag + 1 < e.Args.Length)
        {
            // Für tools/verify-motion-zones.ps1: Gepostete Mausnachrichten erreichen WPF nicht; der Zonen-Editor
            // zieht nach dem Laden des Standbilds ein Rechteck über dieselbe Logik wie die Maus auf.
            ZoneEditorWindow.DevDrag = e.Args[zoneDrag + 1];
        }

        if (e.Args.Contains("--dev-settings"))
        {
            // Für tools/screenshot.ps1: Einstellungen ohne Tray-Rechtsklick öffnen.
            Dispatcher.BeginInvoke(OpenSettings, DispatcherPriority.ApplicationIdle);
        }

        _devReopen = e.Args.Contains("--dev-reopen");

        if (e.Args.Contains("--dev-motion-events"))
        {
            // Für tools/verify-motion-list.ps1: „Bewegungen…“ ohne Tray-Rechtsklick öffnen.
            Dispatcher.BeginInvoke(OpenMotionEvents, DispatcherPriority.ApplicationIdle);
        }

        if (e.Args.Contains("--dev-stream-dialog"))
        {
            // Für tools/verify-stream-dialog.ps1: „Meine Kamera streamen…“ ohne Tray-Rechtsklick öffnen.
            Dispatcher.BeginInvoke(OpenStream, DispatcherPriority.ApplicationIdle);
        }

        if (e.Args.Contains("--dev-about"))
        {
            // Für tools/verify-dialogs.ps1: „Über“ ohne Tray-Rechtsklick öffnen.
            Dispatcher.BeginInvoke(OpenAbout, DispatcherPriority.ApplicationIdle);
        }

        if (e.Args.Contains("--selftest-crash"))
        {
            Dispatcher.BeginInvoke(() => throw new InvalidOperationException("Selbsttest: absichtliche Ausnahme im Dispatcher"));
        }

        if (e.Args.Contains(DevProxyCheck.Argument))
        {
            _ = _services.GetRequiredService<DevProxyCheck>().RunAsync(this);
        }

        if (e.Args.Contains(DevListDevices.Argument))
        {
            _ = _services.GetRequiredService<DevListDevices>().RunAsync(this);
        }

        if (e.Args.Contains(DevMonitor.Argument))
        {
            _ = _services.GetRequiredService<DevMonitor>().RunAsync(this, e.Args);
        }

        if (e.Args.Contains(DevDiscover.Argument))
        {
            _ = _services.GetRequiredService<DevDiscover>().RunAsync(this, e.Args);
        }

        if (e.Args.Contains(DevToggleTest.Argument))
        {
            _ = _services.GetRequiredService<DevToggleTest>().RunAsync(this, e.Args);
        }

        var screenshotIndex = Array.IndexOf(e.Args, DevScreenshotArgument);
        if (screenshotIndex >= 0 && screenshotIndex + 1 < e.Args.Length)
        {
            _ = DevScreenshotAsync(e.Args[screenshotIndex + 1]);
        }

        var trayMenuIndex = Array.IndexOf(e.Args, DevTrayMenuArgument);
        if (trayMenuIndex >= 0 && trayMenuIndex + 1 < e.Args.Length)
        {
            _ = DevTrayMenuAsync(menu, e.Args[trayMenuIndex + 1]);
        }

        var resizeIndex =Array.IndexOf(e.Args, DevResizeArgument);
        if (resizeIndex >= 0 && resizeIndex + 1 < e.Args.Length
            && double.TryParse(e.Args[resizeIndex + 1], System.Globalization.CultureInfo.InvariantCulture, out var widthDip))
        {
            _ = DevResizeAsync(widthDip, e.Args.Contains(DevPinArgument));
        }
#endif
    }

#if DEBUG
    /// <summary>Debug-Argument <c>--dev-resize &lt;dip&gt;</c>: öffnet das Flyout, skaliert es wie beim Ziehen und beendet die App.</summary>
    public const string DevResizeArgument = "--dev-resize";

    /// <summary>Debug-Argument zu <c>--dev-resize</c>: pinnt vorher an und prüft Topmost bei Fokusverlust.</summary>
    public const string DevPinArgument = "--dev-pin";

    /// <summary>Debug-Argument <c>--dev-screenshot &lt;ordner&gt;</c>: nimmt Raster, Einzelansicht und NO SIGNAL auf und beendet die App.</summary>
    public const string DevScreenshotArgument = "--dev-screenshot";

    private async Task DevScreenshotAsync(string folder)
    {
        var live = new HashSet<int>();
        var expected = _settings.Current.Cameras.Count(camera => camera.Enabled) - 1;
        _flyout.TileStateChanged += (_, tile) =>
        {
            if (tile.State == "live")
            {
                live.Add(tile.Channel);
            }
        };
        await Dispatcher.InvokeAsync(_flyout.Show, DispatcherPriority.ApplicationIdle);

        // Angepinnt bleibt das Flyout sichtbar, auch wenn das Skript den Fokus hat.
        _flyout.TogglePin();
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (live.Count < expected && DateTime.UtcNow < deadline)
        {
            await Task.Delay(250);
        }

        _logger.LogInformation("dev-screenshot: {Live} Kacheln live", live.Count);
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4));
            await _flyout.CapturePngAsync(System.IO.Path.Combine(folder, "grid.png"));
            await Task.Delay(TimeSpan.FromSeconds(2));
            await _flyout.CapturePngAsync(System.IO.Path.Combine(folder, "hero.png"));
            await _flyout.PressKeyAsync("1");
            await Task.Delay(TimeSpan.FromSeconds(3));

            // Bedienleiste mit Icons und Schließen-Knopf einblenden (blendet sonst nur bei Mausbewegung ein).
            await _flyout.ShowControlsAsync();
            await Task.Delay(TimeSpan.FromMilliseconds(500));
            await _flyout.CapturePngAsync(System.IO.Path.Combine(folder, "single.png"));

            // Die letzte Kamera ist die absichtlich offline URL.
            await _flyout.PressKeyAsync((expected + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
            await Task.Delay(TimeSpan.FromSeconds(3));
            await _flyout.CapturePngAsync(System.IO.Path.Combine(folder, "nosignal.png"));
            _logger.LogInformation("dev-screenshot: fertig");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "dev-screenshot: Aufnahme fehlgeschlagen");
        }

        Shutdown(0);
    }

    /// <summary>
    /// Debug-Argument <c>--dev-traymenu &lt;ordner&gt;</c>: öffnet das Tray-Menü an fester Position samt Untermenü
    /// „Darstellung“ › „Farb-Look“, speichert Bilder bei 100 % und 200 % und beendet die App.
    /// </summary>
    public const string DevTrayMenuArgument = "--dev-traymenu";

    private async Task DevTrayMenuAsync(TrayMenu menu, string folder)
    {
        System.IO.Directory.CreateDirectory(folder);
        await Dispatcher.InvokeAsync(() =>
        {
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.AbsolutePoint;
            menu.HorizontalOffset = 200;
            menu.VerticalOffset = 200;
            menu.IsOpen = true;
        }, DispatcherPriority.ApplicationIdle);
        await Task.Delay(TimeSpan.FromSeconds(1));
        try
        {
            menu.SetStatePreview(true);
            await Task.Delay(TimeSpan.FromMilliseconds(500));
            foreach (var scale in new[] { 1, 2 })
            {
                SaveVisual(menu, System.IO.Path.Combine(folder, $"traymenu-{scale * 100}.png"), scale);
            }

            menu.SetStatePreview(false);
            menu.OpenAppearanceSubmenus();
            await Task.Delay(TimeSpan.FromSeconds(1));
            foreach (var scale in new[] { 1, 2 })
            {
                foreach (var (name, panel) in menu.SubmenuPanels())
                {
                    SaveVisual(panel, System.IO.Path.Combine(folder, $"traymenu-{name}-{scale * 100}.png"), scale);
                }
            }

            _logger.LogInformation("dev-traymenu: fertig");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "dev-traymenu: Aufnahme fehlgeschlagen");
        }

        menu.IsOpen = false;
        Shutdown(0);
    }

    private static void SaveVisual(FrameworkElement element, string path, int scale)
    {
        var width = (int)Math.Ceiling(element.ActualWidth * scale);
        var height = (int)Math.Ceiling(element.ActualHeight * scale);
        var visual = new System.Windows.Media.DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(new System.Windows.Media.VisualBrush(element), null,
                new Rect(0, 0, element.ActualWidth, element.ActualHeight));
        }

        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, 96 * scale, 96 * scale,
            System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var stream = System.IO.File.Create(path);
        encoder.Save(stream);
    }

    private async Task DevResizeAsync(double widthDip, bool pin)
    {
        await Dispatcher.InvokeAsync(_flyout.Show, DispatcherPriority.ApplicationIdle);
        await Task.Delay(TimeSpan.FromSeconds(3));
        if (pin)
        {
            _flyout.TogglePin();
            _logger.LogInformation("dev-resize: Fokus an den Desktop abgeben");
            NativeMethods.SetForegroundWindow(NativeMethods.GetShellWindow());
            await Task.Delay(TimeSpan.FromSeconds(2));
            _logger.LogInformation("dev-resize: nach Fokusverlust sichtbar = {Visible}, angepinnt = {Pinned}", _flyout.IsVisible, _flyout.IsPinned);
        }

        _logger.LogInformation("dev-resize: Breite {Width} DIP anfordern", widthDip);
        _flyout.ResizeTo(widthDip);
        await Task.Delay(TimeSpan.FromSeconds(1));
        _logger.LogInformation("dev-resize: Ende, flyout.widthDip = {Width}", _settings.Current.Flyout.WidthDip);
        Shutdown(0);
    }
#endif

    /// <summary>
    /// Schließt das Flyout und entfernt das Tray-Icon beim Beenden.
    /// </summary>
    /// <param name="e">Exit-Argumente.</param>
    protected override void OnExit(ExitEventArgs e)
    {
        _powerEvents.Dispose();
        _hotkeys.Dispose();
        _services.GetRequiredService<MotionViewCoordinator>().Dispose();
        _ = _devServeFolder?.DisposeAsync().AsTask();
        _flyout.Dispose();
        _tray.Dispose();
        base.OnExit(e);
    }

#if DEBUG
    private async Task SimulateResumeAsync()
    {
        // Warten, bis die Seite bereit ist und die Kacheln laufen.
        await Task.Delay(TimeSpan.FromSeconds(10));
        _powerEvents.Simulate(DevResumeArgument);
    }
#endif

    /// <summary>
    /// Debug-Argumente der Bewegungserkennung (auch Release mit <c>CCTVTRAY_DEV=1</c>):
    /// <c>--dev-motion-no-ffmpeg</c> und <c>--dev-serve-folder &lt;ordner&gt; [--dev-serve-port &lt;port&gt;]</c>.
    /// </summary>
    private void StartDevMotion(string[] args)
    {
        if (args.Contains(DevMode.MotionNoFfmpegArgument))
        {
            _services.GetRequiredService<MotionMonitorService>().SimulateMissingFfmpeg = true;
        }

        if (args.Contains(DevMode.MotionBusyArgument))
        {
            _services.GetRequiredService<FullscreenGuard>().SimulateBusy = true;
        }

        if (args.Contains(DevMode.MotionPinArgument))
        {
            Dispatcher.BeginInvoke(
                () =>
                {
                    _flyout.Show();
                    _flyout.TogglePin();
                },
                DispatcherPriority.ApplicationIdle);
        }
        var folderIndex = Array.IndexOf(args, DevServeFolder.Argument);
        if (folderIndex < 0 || folderIndex + 1 >= args.Length)
        {
            return;
        }

        var portIndex = Array.IndexOf(args, DevServeFolder.PortArgument);
        var port = portIndex >= 0 && portIndex + 1 < args.Length
            && int.TryParse(args[portIndex + 1], System.Globalization.CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : DevServeFolder.DefaultPort;
        _devServeFolder = new DevServeFolder(
            args[folderIndex + 1], port, _services.GetRequiredService<TimeProvider>(), _services.GetRequiredService<ILogger<DevServeFolder>>());
        _ = StartDevServeFolderAsync(_devServeFolder);
    }

    private async Task StartDevServeFolderAsync(DevServeFolder server)
    {
        try
        {
            await server.StartAsync();
        }
        catch (Exception ex) when (ex is System.IO.IOException or InvalidOperationException)
        {
            _logger.LogError(ex, "dev-serve-folder: Start fehlgeschlagen");
        }
    }

    /// <summary>Debug-Argumente <c>--dev-stream-testsrc</c> und <c>--dev-stream-start</c> (auch Release mit <c>CCTVTRAY_DEV=1</c>).</summary>
    private void StartDevStream(string[] args)
    {
        var stream = _services.GetRequiredService<StreamSessionService>();
        stream.UseTestSource = args.Contains(DevMode.StreamTestSourceArgument);
        if (args.Contains(DevMode.StreamStartArgument))
        {
            _ = DevStartStreamAsync(stream);
        }
    }

    private async Task DevStartStreamAsync(StreamSessionService stream)
    {
        _logger.LogInformation("dev-stream: Start angefordert");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var live = await stream.StartStreamingAsync();
        _logger.LogInformation("dev-stream: live={Live} nach {Milliseconds} ms (Fehler: {Error})",
            live, watch.ElapsedMilliseconds, stream.LastError ?? "–");
    }

    /// <summary>Von einer zweiten Instanz weitergeleitetes Debug-Argument (<see cref="DevMode.ForwardedArguments"/>).</summary>
    private void OnDevMessage(string message)
    {
        var stream = _services.GetRequiredService<StreamSessionService>();
        switch (message)
        {
            case DevMode.StreamStartArgument:
                _ = DevStartStreamAsync(stream);
                break;
            case DevMode.StreamStopArgument:
                _ = stream.StopStreamingAsync();
                break;
            case DevMode.StreamSuspendArgument:
                stream.SimulateSuspend();
                break;
            case DevMode.ExitArgument:
                Shutdown(0);
                break;
            case DevMode.MotionSuspendArgument:
                _services.GetRequiredService<MotionMonitorService>().SimulateSuspend();
                break;
            case DevMode.MotionResumeArgument:
                _services.GetRequiredService<MotionMonitorService>().SimulateResume();
                break;
            case DevMode.MotionInteractArgument:
                _services.GetRequiredService<MotionViewCoordinator>().SimulateInteraction();
                break;
#if DEBUG
            case DevMode.MotionCaptureArgument:
                _ = CaptureMotionAsync();
                break;
#endif
            case DevMode.ReloadConfigArgument:
                ReloadConfig();
                break;
        }
    }

    private void LoadConfig(bool notifyOnSuccess)
    {
        _settings.Load();
        if (_settings.IsFileInvalid)
        {
            _logger.LogWarning("{Error}", _settings.LastError);
            _tray.ShowNotification("Konfiguration ungültig", $"{_settings.LastError}\nEs gilt die letzte gültige Konfiguration.");
        }
        else if (notifyOnSuccess)
        {
            _tray.ShowNotification("Konfiguration neu geladen", $"{_settings.Current.Cameras.Count} Kameras");
        }

        _logger.LogInformation("{Count} Kameras aus {File} geladen", _settings.Current.Cameras.Count, _settings.FilePath);
    }

    private void ReloadConfig() => LoadConfig(notifyOnSuccess: true);

    private void OnSettingsChanged()
    {
        _live.Retain(_settings.Current.Cameras.Select(camera => camera.Id));
        UpdateToolTip();
        if (_hotkeys.Current.ToString() != _settings.Current.Hotkey || !_hotkeyRegistered)
        {
            RegisterHotkey();
        }
    }

    private void RegisterHotkey()
    {
        _hotkeyRegistered = _hotkeys.Register(_settings.Current.Hotkey);
        if (!_hotkeyRegistered && !_hotkeyConflictNotified)
        {
            // Nur einmal je Sitzung melden, damit ein belegter Hotkey nicht bei jedem Neuladen nervt.
            _hotkeyConflictNotified = true;
            _tray.ShowNotification(
                "Hotkey nicht verfügbar",
                $"„{_settings.Current.Hotkey}“ ist bereits belegt oder ungültig. Unter Einstellungen eine andere Kombination wählen.",
                OpenSettings);
        }
    }

    private void UpdateToolTip() => _tray.SetToolTip(_streamLive && _stream is { } stream
        ? StreamTrayText.ToolTip(stream.Viewers)
        : _live.ToolTip(_settings.Current.Cameras.Count));

    private void OnStreamStateChanged(TrayMenu menu, StreamStateChangedEventArgs e)
    {
        _streamLive = StreamTrayText.ShowsLive(e.Current);
        ApplyStreamIndication(menu, e.Current.ToString().ToLowerInvariant());
        _logger.LogInformation("Kontextmenü: {Items}", string.Join(" | ", menu.Headers));
        if (e.Current == StreamSessionState.Failed)
        {
            _logger.LogWarning("Sendung ausgefallen: {Reason}", e.Reason ?? "–");
            _tray.ShowNotification(StreamTrayText.FailedTitle, StreamTrayText.FailedText(e.Reason));
        }
    }

    private void OnStreamViewersChanged(TrayMenu menu)
    {
        if (_streamLive)
        {
            ApplyStreamIndication(menu, "live");
        }
    }

    private void ApplyStreamIndication(TrayMenu menu, string state)
    {
        _tray.SetLive(_streamLive);
        menu.SetStreaming(_streamLive);
        UpdateToolTip();
        _logger.LogInformation("tray stream state={State} viewers={Viewers}", state, _stream?.Viewers ?? 0);
    }

    private async Task StopStreamAsync()
    {
        try
        {
            await _stream!.StopStreamingAsync();
        }
        catch (Exception ex) when (ex is System.IO.IOException or InvalidOperationException or ObjectDisposedException)
        {
            _logger.LogError(ex, "Senden stoppen fehlgeschlagen");
            _tray.ShowNotification("Senden stoppen", "Die Sendung konnte nicht sauber gestoppt werden.");
        }
    }

    private void CopyStreamLink()
    {
        var link = _stream?.ShareUrl()?.AbsoluteUri;
        if (link is null)
        {
            return;
        }

        try
        {
            Clipboard.SetText(link);
            _logger.LogInformation("Stream-Link in die Zwischenablage kopiert");
            _tray.ShowNotification(StreamTrayText.LinkCopiedTitle, link);
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            _logger.LogWarning(ex, "Link konnte nicht in die Zwischenablage kopiert werden");
            _tray.ShowNotification("Stream-Link", "Zwischenablage ist belegt – bitte erneut versuchen.");
        }
    }

    private void SaveAppearance(AppearanceSettings appearance)
    {
        try
        {
            // Save löst Changed aus; das Flyout schickt daraufhin die neue config an die Seite.
            _settings.Save(_settings.Current with { Appearance = appearance });
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.IO.IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Darstellung konnte nicht gespeichert werden");
            _tray.ShowNotification("Darstellung", ex is InvalidOperationException
                ? ex.Message
                : "Die Darstellung konnte nicht gespeichert werden.");
        }
    }

#if DEBUG
    private async Task CaptureMotionAsync()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(_settings.FilePath)!, "motion.png");
        try
        {
            await _flyout.CapturePngAsync(path);
            _logger.LogInformation("dev-motion-capture: {Path} gespeichert", path);
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.IO.IOException)
        {
            _logger.LogError(ex, "dev-motion-capture fehlgeschlagen");
        }
    }
#endif

    private void SaveMotionEnabled(bool enabled)
    {
        try
        {
            // Save löst Changed aus; die Bewegungserkennung startet bzw. stoppt daraufhin ihre Pipelines.
            var current = _settings.Current;
            _settings.Save(current with { Motion = current.Motion with { Enabled = enabled } });
            _logger.LogInformation("motion.enabled = {Enabled} gespeichert", enabled);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.IO.IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Bewegungserkennung konnte nicht umgeschaltet werden");
            _tray.ShowNotification("Bewegungserkennung", "Die Einstellung konnte nicht gespeichert werden.");
        }
    }

    private void SetAutostart(bool enabled)
    {
        try
        {
            _autostart.SetEnabled(enabled);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            _logger.LogError(ex, "Autostart konnte nicht geändert werden");
            _tray.ShowNotification("Autostart", "Der Autostart-Eintrag konnte nicht geändert werden.");
        }
    }

    private void OpenConfigFile()
    {
        if (!System.IO.File.Exists(_settings.FilePath) && !_settings.IsFileInvalid)
        {
            // Datei mit Standardwerten anlegen, damit der Editor etwas zum Öffnen hat.
            _settings.Save(_settings.Current);
        }

        _logger.LogInformation("Öffne {File} im Standard-Editor", _settings.FilePath);
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_settings.FilePath) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            System.Diagnostics.Process.Start("notepad.exe", $"\"{_settings.FilePath}\"");
        }
    }

    private void OpenSettings()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        _flyout.Hide();
        _settingsWindow = new SettingsWindow(new SettingsViewModel(_settings));
        _settingsWindow.Closed += (_, _) =>
        {
            _settingsWindow = null;
            OnDialogClosed("Einstellungen", OpenSettings);
        };
        _settingsWindow.Show();
        _settingsWindow.Activate();
        _logger.LogInformation("Dialog Einstellungen geöffnet");
    }

    private void OpenStream()
    {
        if (_streamWindow is not null)
        {
            _streamWindow.Activate();
            return;
        }

        _flyout.Hide();
        _streamWindow = new StreamWindow(
            new StreamViewModel(
                _settings,
                _services.GetRequiredService<StreamSessionService>(),
                _services.GetRequiredService<DeviceCatalog>(),
                action => Dispatcher.BeginInvoke(action)),
            _services.GetRequiredService<WebViewHost>(),
            _services.GetRequiredService<StreamProxyHandler>().Whitelist,
            _settings.Current,
            _services.GetRequiredService<ILogger<StreamWindow>>());
        _streamWindow.Closed += (_, _) =>
        {
            _streamWindow = null;
            OnDialogClosed("Meine Kamera streamen", OpenStream);
        };
        _streamWindow.Show();
        _streamWindow.Activate();
        _logger.LogInformation("Dialog Meine Kamera streamen geöffnet");
    }

    private void OpenCameras()
    {
        if (_camerasWindow is not null)
        {
            _camerasWindow.Activate();
            return;
        }

        _flyout.Hide();
        _camerasWindow = new CamerasWindow(
            new CamerasViewModel(_settings),
            _services.GetRequiredService<WebViewHost>(),
            _services.GetRequiredService<StreamProxyHandler>().Whitelist,
            _settings,
            _services.GetRequiredService<StreamDiscoveryService>(),
            _services.GetRequiredService<MotionMonitorService>(),
            _services.GetRequiredService<ILogger<CamerasWindow>>());
        _camerasWindow.Closed += (_, _) =>
        {
            _camerasWindow = null;
            OnDialogClosed("Kameraverwaltung", OpenCameras);
        };
        _camerasWindow.Show();
        _camerasWindow.Activate();
        _logger.LogInformation("Kameraverwaltung geöffnet ({Count} Kameras, gesperrt {Locked})", _settings.Current.Cameras.Count, _settings.IsFileInvalid);
    }

    private void OpenAbout()
    {
        if (_aboutWindow is not null)
        {
            _aboutWindow.Activate();
            return;
        }

        _aboutWindow = new AboutWindow();
        _aboutWindow.Closed += (_, _) =>
        {
            _aboutWindow = null;
            OnDialogClosed("Über", OpenAbout);
        };
        _aboutWindow.Show();
        _aboutWindow.Activate();
        _logger.LogInformation("Dialog Über geöffnet");
    }

    private void OpenMotionEvents()
    {
        if (_motionEventsWindow is not null)
        {
            _motionEventsWindow.Activate();
            return;
        }

        _flyout.Hide();
        var monitor = _services.GetRequiredService<MotionMonitorService>();
        var viewModel = new MotionEventsViewModel(monitor.Store);
        void OnStored(object? sender, Core.Motion.MotionEvent stored) => Dispatcher.BeginInvoke(() => viewModel.OnEventStored(stored));
        viewModel.ShowCameraRequested += (_, cameraId) =>
        {
            _logger.LogInformation("Bewegungen: Kamera {Camera} anzeigen", cameraId);
            _flyout.SendMotionView("select", cameraId);
            _flyout.Show();
        };
        monitor.EventStored += OnStored;
        _motionEventsWindow = new MotionEventsWindow(viewModel);
        _motionEventsWindow.Closed += (_, _) =>
        {
            monitor.EventStored -= OnStored;
            _motionEventsWindow = null;
            OnDialogClosed("Bewegungen", OpenMotionEvents);
        };
        _motionEventsWindow.Show();
        _motionEventsWindow.Activate();
        _logger.LogInformation("Dialog Bewegungen geöffnet ({Folder})", monitor.Store.Folder);
    }

    private void OnDialogClosed(string name, Action reopen)
    {
        _logger.LogInformation("Dialog {Name} geschlossen", name);
#if DEBUG
        // Für tools/verify-dialogs.ps1: jeden Dialog nach dem ersten Schließen einmal erneut öffnen.
        if (_devReopen && _devReopened.Add(name))
        {
            _ = Task.Delay(TimeSpan.FromSeconds(2)).ContinueWith(
                _ => Dispatcher.BeginInvoke(reopen, DispatcherPriority.ApplicationIdle), TaskScheduler.Default);
        }
#endif
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger.LogError(e.Exception, "Unbehandelte Ausnahme im UI-Thread");
        e.Handled = true;
    }
}
