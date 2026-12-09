using System.IO;
using CctvTray.App.Discovery;
using CctvTray.App.Flyout;
using CctvTray.App.Motion;
using CctvTray.App.Platform;
using CctvTray.App.Snapshots;
using CctvTray.App.Streaming;
using CctvTray.App.Tray;
using CctvTray.App.Updates;
using CctvTray.App.Web;
using CctvTray.Core.Motion;
using CctvTray.Core.Playback;
using CctvTray.Core.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Velopack;

namespace CctvTray.App;

/// <summary>
/// Einstiegspunkt: Velopack-Hook, Logging, Generic Host und WPF-Anwendung.
/// </summary>
public static class Program
{
    /// <summary>
    /// Startet die Anwendung.
    /// </summary>
    /// <param name="args">Kommandozeilenargumente.</param>
    /// <returns>Exit-Code des Prozesses.</returns>
    [STAThread]
    public static int Main(string[] args)
    {
        VelopackApp.Build().Run();

        // Zweiter Start: Flyout der laufenden Instanz öffnen und sofort beenden (contracts/ui-contract.md › Kommandozeile).
        using var instance = SingleInstance.TryAcquire();
        if (instance is null)
        {
            // Debug-Argumente wie --dev-stream-stop gehen an die laufende Instanz statt „show“.
            var devMessage = DevMode.ForwardedMessage(args);
            if (devMessage is not null)
            {
                return SingleInstance.Signal(devMessage) ? 0 : 1;
            }

            if (!args.Contains(AutostartService.Argument))
            {
                SingleInstance.SignalShow();
            }

            return 0;
        }

        var home = SettingsStore.ResolveHome();
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(
                Path.Combine(home, "logs", "cctvtray-.log"),
                rollingInterval: RollingInterval.Day,
                rollOnFileSizeLimit: true,
                fileSizeLimitBytes: 1_048_576,
                retainedFileCountLimit: 5,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        try
        {
            var builder = Host.CreateApplicationBuilder(args);
            builder.Logging.ClearProviders();
            builder.Logging.AddSerilog(Log.Logger, dispose: false);
            builder.Services.AddSingleton(_ => new SettingsStore());
            builder.Services.AddSingleton<TrayIconService>();
            builder.Services.AddSingleton<ProxyWhitelist>();
            builder.Services.AddSingleton(sp => new SegmentCache(sp.GetRequiredService<TimeProvider>()));
            builder.Services.AddSingleton(sp => new StreamProxy(sp.GetRequiredService<ProxyWhitelist>())
            {
                SegmentCache = sp.GetRequiredService<SegmentCache>(),
            });
            builder.Services.AddSingleton<StreamProxyHandler>();
            builder.Services.AddSingleton<WebViewHost>();
            builder.Services.AddSingleton<SnapshotService>();
            builder.Services.AddSingleton(TimeProvider.System);
            builder.Services.AddSingleton<FlyoutController>();
            builder.Services.AddSingleton<PowerEvents>();
            builder.Services.AddSingleton(instance);
            builder.Services.AddSingleton<HotkeyService>();
            builder.Services.AddSingleton<AutostartService>();
            builder.Services.AddSingleton<UpdateService>();
            builder.Services.AddSingleton<StreamDiscoveryService>();
            builder.Services.AddSingleton<DeviceCatalog>();
            builder.Services.AddSingleton<JobObject>();
            builder.Services.AddSingleton<EncoderProbe>();
            builder.Services.AddSingleton<StreamSessionService>();
            builder.Services.AddHostedService(sp => sp.GetRequiredService<StreamSessionService>());
            builder.Services.AddSingleton<MotionFrameGrabber>();
            builder.Services.AddSingleton<MotionMonitorService>();
            builder.Services.AddHostedService(sp => sp.GetRequiredService<MotionMonitorService>());
            builder.Services.AddSingleton<FullscreenGuard>();
            builder.Services.AddSingleton<MotionViewCoordinator>();
#if DEBUG
            builder.Services.AddTransient<DevListDevices>();
            builder.Services.AddTransient<DevDiscover>();
            builder.Services.AddTransient<DevProxyCheck>();
            builder.Services.AddTransient<DevMonitor>();
            builder.Services.AddTransient<DevToggleTest>();
#endif
            builder.Services.AddSingleton<App>();

            using var host = builder.Build();
            var logger = host.Services.GetRequiredService<ILogger<App>>();
            logger.LogInformation("CCTV Tray {Version} startet (Basisordner {Home})",
                typeof(Program).Assembly.GetName().Version, home);

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                logger.LogCritical(e.ExceptionObject as Exception, "Unbehandelte Ausnahme (Prozessende: {Terminating})", e.IsTerminating);
            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                logger.LogError(e.Exception, "Unbeobachtete Task-Ausnahme");
                e.SetObserved();
            };

            host.Start();
            var app = host.Services.GetRequiredService<App>();
            app.InitializeComponent();
            var exitCode = app.Run();
            host.StopAsync().GetAwaiter().GetResult();
            logger.LogInformation("CCTV Tray beendet mit Exit-Code {ExitCode}", exitCode);
            return exitCode;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Start fehlgeschlagen");
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
