using System.IO;
using CctvTray.App.Platform;
using CctvTray.App.Streaming;
using CctvTray.Core.Motion;
using CctvTray.Core.Playback;
using CctvTray.Core.Settings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace CctvTray.App.Motion;

/// <summary>
/// Bewegungserkennung im Hintergrund (specs/003 plan.md, FR-202, FR-208, FR-211): startet und stoppt je überwachter
/// Kamera eine <see cref="MotionPipeline"/> nach den Settings (auch nach „Konfiguration neu laden“), unabhängig vom
/// Flyout. Standby stoppt alle Pipelines, Resume startet sie neu. Räumt den Ereignisspeicher beim Start und stündlich auf.
/// </summary>
public sealed class MotionMonitorService : IHostedService, IAsyncDisposable
{
    /// <summary>Takt des Aufräumens.</summary>
    public static readonly TimeSpan RetentionInterval = TimeSpan.FromHours(1);

    private readonly SettingsStore _settings;
    private readonly StreamProxy _proxy;
    private readonly JobObject _job;
    private readonly MotionFrameGrabber _grabber;
    private readonly TimeProvider _time;
    private readonly ILoggerFactory _loggers;
    private readonly ILogger<MotionMonitorService> _logger;
    private readonly MotionRetention _retention;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<Guid, MotionPipeline> _pipelines = [];
    private ITimer? _retentionTimer;
    private bool _suspended;
    private bool _stopped;
    private bool _subscribed;
    private bool _missingLogged;

    /// <summary>Erzeugt den Dienst; er arbeitet erst nach <see cref="StartAsync"/>.</summary>
    /// <param name="settings">Settings mit Abschnitt <c>motion</c> und <c>cameras[].motion</c>.</param>
    /// <param name="proxy">Proxy der Wiedergabe (Cookies, Whitelist, Segment-Cache).</param>
    /// <param name="job">Job-Objekt für ffmpeg.</param>
    /// <param name="grabber">Ereignisbilder.</param>
    /// <param name="time">Zeitquelle.</param>
    /// <param name="loggers">Logger-Fabrik.</param>
    public MotionMonitorService(
        SettingsStore settings,
        StreamProxy proxy,
        JobObject job,
        MotionFrameGrabber grabber,
        TimeProvider time,
        ILoggerFactory loggers)
    {
        ArgumentNullException.ThrowIfNull(loggers);
        _settings = settings;
        _proxy = proxy;
        _job = job;
        _grabber = grabber;
        _time = time;
        _loggers = loggers;
        _logger = loggers.CreateLogger<MotionMonitorService>();
        Store = new MotionEventStore(
            MotionEventStore.ResolveFolder(
                Environment.GetEnvironmentVariable(SettingsStore.HomeVariable),
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)),
            new PhysicalMotionFileSystem());
        _retention = new MotionRetention(Store, time);
    }

    /// <summary>Bewegung einer Kamera hat begonnen oder geendet (auf beliebigem Thread).</summary>
    public event EventHandler<MotionChangedEventArgs>? MotionChanged;

    /// <summary>Ein Ereignis wurde gespeichert oder abgeschlossen (auf beliebigem Thread).</summary>
    public event EventHandler<MotionEvent>? EventStored;

    /// <summary>Ereignisspeicher (für das Fenster „Bewegungen…“).</summary>
    public MotionEventStore Store { get; }

    /// <summary>Ereignisbilder und aktuelles Bild für den Zonen-Editor.</summary>
    public MotionFrameGrabber Grabber => _grabber;

    /// <summary><c>true</c>, wenn Kameras überwacht werden sollen, ffmpeg aber fehlt.</summary>
    public bool IsUnavailable { get; private set; }

    /// <summary><c>true</c>, wenn ffmpeg vorhanden ist und Kameras überwacht werden könnten (Abschnitt „Bewegung“ im Kameradialog).</summary>
    public bool IsFfmpegAvailable => !SimulateMissingFfmpeg && FfmpegLocator.TryFind() is not null;

    /// <summary>Tut so, als fehle ffmpeg (Debug-Argument <c>--dev-motion-no-ffmpeg</c>).</summary>
    public bool SimulateMissingFfmpeg { get; set; }

    /// <summary>IDs der Kameras mit laufender Pipeline.</summary>
    public IReadOnlyCollection<Guid> MonitoredCameras
    {
        get
        {
            lock (_pipelines)
            {
                return [.. _pipelines.Keys];
            }
        }
    }

    /// <summary>Lädt alle gespeicherten Ereignisse, neueste zuerst.</summary>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Ereignisse.</returns>
    public Task<IReadOnlyList<MotionEvent>> LoadEventsAsync(CancellationToken cancellationToken = default) =>
        Store.LoadAsync(cancellationToken);

    /// <summary>Meldet sich für Settings und Standby an, räumt auf und startet die Pipelines.</summary>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Ein abgeschlossener Task.</returns>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _settings.Changed += OnSettingsChanged;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        _subscribed = true;
        _retentionTimer = _time.CreateTimer(_ => _ = RunRetentionAsync(), null, TimeSpan.FromSeconds(5), RetentionInterval);
        RequestReconcile("Start");
        return Task.CompletedTask;
    }

    /// <summary>App-Ende: stoppt alle Pipelines.</summary>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Ein Task, der nach dem Stopp endet.</returns>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Unsubscribe();
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _stopped = true;
            await StopAllAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Verhält sich wie ein Standby-Beginn (für <c>--dev-motion-suspend</c>).</summary>
    public void SimulateSuspend() => OnSuspendChanged(true, "Standby (simuliert)");

    /// <summary>Verhält sich wie ein Standby-Ende (für <c>--dev-motion-resume</c>).</summary>
    public void SimulateResume() => OnSuspendChanged(false, "Standby beendet (simuliert)");

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await StopAsync(CancellationToken.None).ConfigureAwait(false);
        _gate.Dispose();
    }

    private void OnSettingsChanged(object? sender, EventArgs e) => RequestReconcile("Settings");

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend)
        {
            OnSuspendChanged(true, "Standby");
        }
        else if (e.Mode == PowerModes.Resume)
        {
            OnSuspendChanged(false, "Standby beendet");
        }
    }

    private void OnSuspendChanged(bool suspended, string reason)
    {
        _suspended = suspended;
        RequestReconcile(reason);
    }

    private void RequestReconcile(string reason) => _ = Task.Run(() => ReconcileAsync(reason));

    private async Task ReconcileAsync(string reason)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_stopped)
            {
                return;
            }

            var targets = _suspended ? [] : MotionTarget.From(_settings.Current);
            var ffmpeg = SimulateMissingFfmpeg ? null : FfmpegLocator.TryFind();
            IsUnavailable = targets.Count > 0 && ffmpeg is null;
            if (IsUnavailable)
            {
                if (!_missingLogged)
                {
                    _missingLogged = true;
                    LogMissingFfmpeg(_logger, FfmpegLocator.ExpectedPath, targets.Count);
                }

                targets = [];
            }

            var wanted = targets.ToDictionary(t => t.CameraId);
            List<MotionPipeline> stale;
            lock (_pipelines)
            {
                stale = [.. _pipelines.Values.Where(p =>
                    !wanted.TryGetValue(p.Target.CameraId, out var target) || p.Target.NeedsRestart(target))];
                foreach (var pipeline in stale)
                {
                    _pipelines.Remove(pipeline.Target.CameraId);
                }

                // Empfindlichkeit und Zonen wirken ohne Neustart auf den laufenden Detektor.
                foreach (var pipeline in _pipelines.Values)
                {
                    var target = wanted[pipeline.Target.CameraId];
                    if (target.Signature != pipeline.Target.Signature)
                    {
                        pipeline.Reconfigure(target);
                    }
                }
            }

            await Task.WhenAll(stale.Select(p => p.DisposeAsync().AsTask())).ConfigureAwait(false);

            var started = 0;
            foreach (var target in targets)
            {
                lock (_pipelines)
                {
                    if (_pipelines.ContainsKey(target.CameraId))
                    {
                        continue;
                    }

                    var pipeline = new MotionPipeline(
                        target, ffmpeg!, _proxy, _job, _grabber, Store, _time, _loggers, NameOf,
                        args => MotionChanged?.Invoke(this, args),
                        motionEvent => EventStored?.Invoke(this, motionEvent));
                    _pipelines.Add(target.CameraId, pipeline);
                    pipeline.Start();
                    started++;
                }
            }

            if (stale.Count > 0 || started > 0)
            {
                LogReconciled(_logger, reason, targets.Count, started, stale.Count);
            }
        }
        catch (Exception ex)
        {
            LogReconcileFailed(_logger, ex);
        }
        finally
        {
            _gate.Release();
        }
    }

    private string? NameOf(Guid cameraId) => _settings.Current.Cameras.FirstOrDefault(c => c.Id == cameraId)?.Name;

    private async Task StopAllAsync()
    {
        List<MotionPipeline> all;
        lock (_pipelines)
        {
            all = [.. _pipelines.Values];
            _pipelines.Clear();
        }

        _retentionTimer?.Dispose();
        _retentionTimer = null;
        await Task.WhenAll(all.Select(p => p.DisposeAsync().AsTask())).ConfigureAwait(false);
        if (all.Count > 0)
        {
            LogStoppedAll(_logger, all.Count);
        }
    }

    private async Task RunRetentionAsync()
    {
        try
        {
            var motion = _settings.Current.Motion;
            var removed = await _retention.RunAsync(motion.RetentionDays, motion.MaxStorageMb).ConfigureAwait(false);
            LogRetention(_logger, removed, Store.Folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogRetentionFailed(_logger, ex);
        }
    }

    private void Unsubscribe()
    {
        if (_subscribed)
        {
            _subscribed = false;
            _settings.Changed -= OnSettingsChanged;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        }
    }

    // Kein [LoggerMessage]: Der Generator läuft im WPF-Hilfsprojekt (*_wpftmp.csproj) ab SDK 10.0.4xx doppelt (CS0757/CS0102).
    private static void LogMissingFfmpeg(ILogger logger, string path, int count) =>
        logger.LogWarning("Bewegungserkennung aus: ffmpeg fehlt unter {Path} ({Count} Kameras mit Erkennung)", path, count);

    private static void LogReconciled(ILogger logger, string reason, int monitored, int started, int stopped) =>
        logger.LogInformation("Bewegung: {Monitored} Kameras überwacht ({Reason}: {Started} gestartet, {Stopped} gestoppt)", monitored, reason, started, stopped);

    private static void LogReconcileFailed(ILogger logger, Exception exception) =>
        logger.LogError(exception, "Bewegung: Pipelines konnten nicht abgeglichen werden");

    private static void LogStoppedAll(ILogger logger, int count) =>
        logger.LogInformation("Bewegung: {Count} Pipelines beim Beenden gestoppt", count);

    private static void LogRetention(ILogger logger, int removed, string folder) =>
        logger.LogInformation("Bewegung: Aufräumen in {Folder}, {Removed} Ereignisse gelöscht", folder, removed);

    private static void LogRetentionFailed(ILogger logger, Exception exception) =>
        logger.LogWarning(exception, "Bewegung: Aufräumen fehlgeschlagen");
}
