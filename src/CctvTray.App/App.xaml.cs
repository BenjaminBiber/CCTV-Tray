using System.Windows;
using System.Windows.Threading;
using CctvTray.App.Flyout;
using CctvTray.App.Platform;
using CctvTray.App.Tray;
using CctvTray.Core.Settings;
#if DEBUG
using CctvTray.App.Web;
using Microsoft.Extensions.DependencyInjection;
#endif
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

    /// <summary>
    /// Erzeugt die Anwendung mit ihren Diensten.
    /// </summary>
    /// <param name="logger">Logger der Anwendung.</param>
    /// <param name="tray">Tray-Icon-Dienst.</param>
    /// <param name="flyout">Flyout, das der Tray-Linksklick umschaltet.</param>
    /// <param name="settings">Konfiguration, die beim Start geladen wird.</param>
    /// <param name="powerEvents">Beobachter für Standby- und Netzwerk-Ende.</param>
    /// <param name="services">Dienste für später erzeugte Fenster und Prüfungen.</param>
    public App(
        ILogger<App> logger,
        TrayIconService tray,
        FlyoutController flyout,
        SettingsStore settings,
        PowerEvents powerEvents,
        IServiceProvider services)
    {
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
        _tray.ExitRequested += (_, _) => Shutdown(0);
        _tray.LeftClicked += (_, _) => _flyout.Toggle();
        _tray.Show();

        _settings.Load();
        if (_settings.IsFileInvalid)
        {
            _logger.LogWarning("{Error}", _settings.LastError);
            _tray.ShowNotification("Konfiguration ungültig", $"{_settings.LastError}\nEs gilt die letzte gültige Konfiguration.");
        }

        _logger.LogInformation("{Count} Kameras aus {File} geladen", _settings.Current.Cameras.Count, _settings.FilePath);
        _powerEvents.Start();

        if (e.Args.Contains(ShowArgument))
        {
            Dispatcher.BeginInvoke(_flyout.Show, DispatcherPriority.ApplicationIdle);
        }

#if DEBUG
        if (e.Args.Contains(DevResumeArgument))
        {
            _ = SimulateResumeAsync();
        }

        if (e.Args.Contains("--selftest-crash"))
        {
            Dispatcher.BeginInvoke(() => throw new InvalidOperationException("Selbsttest: absichtliche Ausnahme im Dispatcher"));
        }

        if (e.Args.Contains(DevProxyCheck.Argument))
        {
            _ = _services.GetRequiredService<DevProxyCheck>().RunAsync(this);
        }

        if (e.Args.Contains(DevMonitor.Argument))
        {
            _ = _services.GetRequiredService<DevMonitor>().RunAsync(this, e.Args);
        }

        if (e.Args.Contains(DevToggleTest.Argument))
        {
            _ = _services.GetRequiredService<DevToggleTest>().RunAsync(this, e.Args);
        }
#endif
    }

    /// <summary>
    /// Schließt das Flyout und entfernt das Tray-Icon beim Beenden.
    /// </summary>
    /// <param name="e">Exit-Argumente.</param>
    protected override void OnExit(ExitEventArgs e)
    {
        _powerEvents.Dispose();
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

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger.LogError(e.Exception, "Unbehandelte Ausnahme im UI-Thread");
        e.Handled = true;
    }
}
