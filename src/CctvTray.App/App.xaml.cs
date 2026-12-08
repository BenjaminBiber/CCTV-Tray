using System.Windows;
using System.Windows.Threading;
using CctvTray.App.Tray;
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
    private readonly ILogger<App> _logger;
    private readonly TrayIconService _tray;
    private readonly IServiceProvider _services;

    /// <summary>
    /// Erzeugt die Anwendung mit ihren Diensten.
    /// </summary>
    /// <param name="logger">Logger der Anwendung.</param>
    /// <param name="tray">Tray-Icon-Dienst.</param>
    /// <param name="services">Dienste für später erzeugte Fenster und Prüfungen.</param>
    public App(ILogger<App> logger, TrayIconService tray, IServiceProvider services)
    {
        _logger = logger;
        _tray = tray;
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
        _tray.Show();

#if DEBUG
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
#endif
    }

    /// <summary>
    /// Entfernt das Tray-Icon beim Beenden.
    /// </summary>
    /// <param name="e">Exit-Argumente.</param>
    protected override void OnExit(ExitEventArgs e)
    {
        _tray.Dispose();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger.LogError(e.Exception, "Unbehandelte Ausnahme im UI-Thread");
        e.Handled = true;
    }
}
