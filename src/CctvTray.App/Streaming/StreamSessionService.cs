using System.IO;
using System.Net;
using CctvTray.App.Platform;
using CctvTray.Core.Settings;
using CctvTray.Core.Streaming;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace CctvTray.App.Streaming;

/// <summary>
/// Sendesitzung der App: verbindet <see cref="StreamSession"/> mit ffmpeg, Encoder-Wahl, Settings (Token, Port, Geräte)
/// und dem App-Lebenszyklus. Standby und App-Ende stoppen die Sitzung (spec 002 FR-110).
/// </summary>
public sealed partial class StreamSessionService : IHostedService, IAsyncDisposable
{
    /// <summary>Elternordner der Arbeitsordner: <c>%LocalAppData%\Temp\CCTVTray-stream</c>.</summary>
    public static readonly string WorkRoot = Path.Combine(Path.GetTempPath(), "CCTVTray-stream");

    private static readonly TimeSpan ViewerPollInterval = TimeSpan.FromSeconds(2);

    private readonly SettingsStore _settings;
    private readonly EncoderProbe _probe;
    private readonly JobObject _job;
    private readonly TimeProvider _time;
    private readonly ILogger<StreamSessionService> _logger;
    private readonly ILogger<FfmpegProcess> _ffmpegLogger;
    private readonly StreamSession _session;
    private readonly Lock _lock = new();
    private ITimer? _viewerTimer;
    private int _viewers;
    private string? _ffmpegPath;
    private string? _error;
    private string? _token;
    private bool _subscribed;

    /// <summary>Erzeugt den Dienst; die Sitzung ist gestoppt.</summary>
    /// <param name="settings">Settings mit Abschnitt <c>stream</c>.</param>
    /// <param name="probe">Encoder-Wahl.</param>
    /// <param name="job">Job-Objekt, in dem ffmpeg läuft.</param>
    /// <param name="time">Zeitquelle.</param>
    /// <param name="loggers">Logger-Fabrik.</param>
    public StreamSessionService(SettingsStore settings, EncoderProbe probe, JobObject job, TimeProvider time, ILoggerFactory loggers)
    {
        ArgumentNullException.ThrowIfNull(loggers);
        _settings = settings;
        _probe = probe;
        _job = job;
        _time = time;
        _logger = loggers.CreateLogger<StreamSessionService>();
        _ffmpegLogger = loggers.CreateLogger<FfmpegProcess>();
        _session = new StreamSession(StartEncoder, time, loggers);
        _session.StateChanged += OnSessionStateChanged;
    }

    /// <summary>Zustand wechselt (auf beliebigem Thread).</summary>
    public event EventHandler<StreamStateChangedEventArgs>? StateChanged;

    /// <summary>Zahl der Zuschauer hat sich geändert (auf beliebigem Thread).</summary>
    public event EventHandler<int>? ViewersChanged;

    /// <summary>Aktueller Zustand.</summary>
    public StreamSessionState State => _session.State;

    /// <summary>Letzte Fehlermeldung (Deutsch, für Dialog und Benachrichtigung); <c>null</c>, solange keiner auftrat.</summary>
    public string? LastError => _error;

    /// <summary>Aktuelle Zuschauerzahl.</summary>
    public int Viewers => _viewers;

    /// <summary>Testbild statt Webcam senden (Debug-Argument <c>--dev-stream-testsrc</c>).</summary>
    public bool UseTestSource { get; set; }

    /// <summary>Lokale Adresse der laufenden Sendung (127.0.0.1); <c>null</c>, wenn keine läuft.</summary>
    public Uri? LocalUrl
    {
        get
        {
            var port = _session.Port;
            var token = _token;
            return port == 0 || token is null ? null : StreamUrlBuilder.Build(IPAddress.Loopback, port, token);
        }
    }

    /// <summary>Räumt Arbeitsordner früherer Läufe auf und meldet sich für Standby an.</summary>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Ein abgeschlossener Task.</returns>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            var deleted = StreamSession.DeleteStaleDirectories(WorkRoot);
            if (deleted > 0)
            {
                LogStaleDeleted(_logger, deleted, WorkRoot);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogStaleFailed(_logger, ex);
        }

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        _subscribed = true;
        return Task.CompletedTask;
    }

    /// <summary>App-Ende: stoppt eine laufende Sendung.</summary>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Ein Task, der nach dem Stopp endet.</returns>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Unsubscribe();

        // Läuft nach dem Ende des Dispatchers auf dem UI-Thread: keine Fortsetzung darf dorthin zurück wollen.
        await _session.StopAsync("App-Ende", cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Startet eine Sendung mit den gespeicherten Einstellungen.</summary>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns><see langword="true"/>, wenn die Sendung live ist; sonst steht der Grund in <see cref="LastError"/>.</returns>
    public async Task<bool> StartStreamingAsync(CancellationToken cancellationToken = default)
    {
        if (State != StreamSessionState.Stopped)
        {
            return State == StreamSessionState.Live;
        }

        _error = null;
        SuggestedPort = null;
        var ffmpeg = FfmpegLocator.TryFind();
        if (ffmpeg is null)
        {
            return Fail($"ffmpeg fehlt unter {FfmpegLocator.ExpectedPath}.");
        }

        _ffmpegPath = ffmpeg;
        var encoder = await _probe.GetAsync(ffmpeg, cancellationToken);
        if (encoder is null)
        {
            return Fail("Kein H.264-Encoder verfügbar.");
        }

        var stream = _settings.Current.Stream;
        if (!UseTestSource && string.IsNullOrEmpty(stream.VideoDevice))
        {
            return Fail("Keine Webcam gewählt.");
        }

        var addresses = BindAddresses(stream);
        if (!IsPortFree(stream.Port, addresses))
        {
            SuggestedPort = PortSuggester.NextFree(stream.Port, p => IsPortFree(p, addresses));
            return Fail(StreamDialogText.PortBusy(stream.Port, SuggestedPort));
        }

        var token = EnsureToken(stream);
        _token = token;
        var request = new StreamSessionRequest(encoder, stream.Quality, token, stream.Port, addresses, WorkRoot)
        {
            VideoDevice = stream.VideoDevice,
            AudioDevice = stream.AudioDevice,
            TestSource = UseTestSource,
        };
        var live = await _session.StartAsync(request, cancellationToken);
        if (!live && State == StreamSessionState.Stopped)
        {
            _error ??= _session.LastError;
        }

        return live;
    }

    /// <summary>Freier Port als Vorschlag, wenn der letzte Start am belegten Port scheiterte; sonst <c>null</c>.</summary>
    public int? SuggestedPort { get; private set; }

    /// <summary>Token der Sendung bzw. der gespeicherte Token; <c>null</c>, solange noch keiner erzeugt wurde.</summary>
    public string? Token => _token ?? _settings.Current.Stream.Token;

    /// <summary>
    /// Erzeugt einen neuen Token, speichert ihn und übergibt ihn sofort einem laufenden Server;
    /// der alte Link liefert danach 404 (spec 002 FR-107).
    /// </summary>
    /// <returns>Der neue Token.</returns>
    public string RenewToken()
    {
        var token = StreamToken.Create();
        _settings.Save(_settings.Current with { Stream = _settings.Current.Stream with { Token = token } });
        _token = token;
        _session.ChangeToken(token);
        LogTokenRenewed(_logger);
        return token;
    }

    /// <summary>Adresse für Zuschauer: gewählte bzw. bevorzugte LAN-Adresse, sonst 127.0.0.1.</summary>
    /// <returns>Der Link; <c>null</c>, solange kein Token existiert.</returns>
    public Uri? ShareUrl()
    {
        var token = Token;
        if (token is null)
        {
            return null;
        }

        var stream = _settings.Current.Stream;
        var port = _session.Port != 0 ? _session.Port : stream.Port;
        var addresses = BindAddresses(stream);
        return StreamUrlBuilder.Build(addresses[^1], port, token);
    }

    /// <summary>Stoppt die laufende Sendung.</summary>
    /// <param name="reason">Anlass für das Log.</param>
    /// <returns>Ein Task, der nach dem Aufräumen endet.</returns>
    public Task StopStreamingAsync(string reason = "Senden stoppen") => _session.StopAsync(reason);

    /// <summary>Verhält sich wie ein Standby-Beginn (für <c>--dev-stream-suspend</c>).</summary>
    public void SimulateSuspend() => OnSuspend("Standby (simuliert)");

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Unsubscribe();
        await _session.DisposeAsync().ConfigureAwait(false);
        StopViewerTimer();
    }

    private IStreamEncoder StartEncoder(IReadOnlyList<string> arguments)
    {
        var path = _ffmpegPath ?? throw new InvalidOperationException("ffmpeg fehlt.");
        return FfmpegProcess.Start(path, arguments, _job, _ffmpegLogger, _time);
    }

    private string EnsureToken(StreamSettings stream)
    {
        if (!string.IsNullOrEmpty(stream.Token))
        {
            return stream.Token;
        }

        var token = StreamToken.Create();
        try
        {
            _settings.Save(_settings.Current with { Stream = stream with { Token = token } });
            LogTokenCreated(_logger);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            // Die Sendung läuft trotzdem; der Link gilt dann nur bis zum nächsten Start.
            LogTokenNotSaved(_logger, ex);
        }

        return token;
    }

    private List<IPAddress> BindAddresses(StreamSettings stream)
    {
        var addresses = new List<IPAddress> { IPAddress.Loopback };
        var candidates = LanAddressSelector.Select(LanAddressSelector.ReadSystemAdapters());
        var chosen = candidates.FirstOrDefault(c => c.Address.ToString() == stream.BindAddress) ?? candidates.FirstOrDefault();
        if (chosen is null)
        {
            LogNoLan(_logger);
        }
        else
        {
            addresses.Add(chosen.Address);
        }

        return addresses;
    }

    private static bool IsPortFree(int port, IEnumerable<IPAddress> addresses)
    {
        foreach (var address in addresses)
        {
            var listener = new System.Net.Sockets.TcpListener(address, port) { ExclusiveAddressUse = true };
            try
            {
                listener.Start();
            }
            catch (System.Net.Sockets.SocketException)
            {
                return false;
            }
            finally
            {
                listener.Stop();
            }
        }

        return true;
    }

    private bool Fail(string message)
    {
        _error = message;
        LogStartRejected(_logger, message);
        return false;
    }

    private void OnSessionStateChanged(object? sender, StreamStateChangedEventArgs e)
    {
        if (e.Current == StreamSessionState.Failed)
        {
            _error = e.Reason;
        }

        if (e.Current == StreamSessionState.Live)
        {
            StartViewerTimer();
        }
        else if (e.Current == StreamSessionState.Stopped)
        {
            StopViewerTimer();
            SetViewers(0);
        }

        StateChanged?.Invoke(this, e);
    }

    private void StartViewerTimer()
    {
        lock (_lock)
        {
            _viewerTimer?.Dispose();
            _viewerTimer = _time.CreateTimer(_ => SetViewers(_session.Viewers.Count), null, ViewerPollInterval, ViewerPollInterval);
        }
    }

    private void StopViewerTimer()
    {
        lock (_lock)
        {
            _viewerTimer?.Dispose();
            _viewerTimer = null;
        }
    }

    private void SetViewers(int count)
    {
        if (Interlocked.Exchange(ref _viewers, count) != count)
        {
            LogViewers(_logger, count);
            ViewersChanged?.Invoke(this, count);
        }
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend)
        {
            OnSuspend("Standby");
        }
    }

    private void OnSuspend(string reason)
    {
        if (State is StreamSessionState.Stopped)
        {
            return;
        }

        LogSuspend(_logger, reason);
        _ = StopAfterSuspendAsync(reason);
    }

    private async Task StopAfterSuspendAsync(string reason)
    {
        try
        {
            await _session.StopAsync(reason).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException)
        {
            LogSuspendStopFailed(_logger, ex);
        }
    }

    private void Unsubscribe()
    {
        if (_subscribed)
        {
            _subscribed = false;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sendung: {Count} alte Arbeitsordner unter {Root} gelöscht")]
    private static partial void LogStaleDeleted(ILogger logger, int count, string root);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sendung: alte Arbeitsordner konnten nicht gelöscht werden")]
    private static partial void LogStaleFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sendung nicht gestartet: {Message}")]
    private static partial void LogStartRejected(ILogger logger, string message);

    [LoggerMessage(Level = LogLevel.Information, Message = "Sendung: neuer Token erzeugt und gespeichert")]
    private static partial void LogTokenCreated(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Sendung: Link erneuert, alter Token ungültig")]
    private static partial void LogTokenRenewed(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sendung: neuer Token konnte nicht gespeichert werden")]
    private static partial void LogTokenNotSaved(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sendung: keine LAN-Adresse gefunden, nur 127.0.0.1")]
    private static partial void LogNoLan(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Sendung: {Count} Zuschauer")]
    private static partial void LogViewers(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Sendung: {Reason} – Sendung wird gestoppt")]
    private static partial void LogSuspend(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Sendung: Stopp bei Standby fehlgeschlagen")]
    private static partial void LogSuspendStopFailed(ILogger logger, Exception exception);
}
