using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CctvTray.Core.Streaming;

/// <summary>
/// Eine Sendesitzung: Arbeitsordner, <see cref="StreamHttpServer"/> und Encoder-Prozess mit Zustandsautomat
/// (<see cref="StreamSessionTransitions"/>), sauberem Stopp und Fehlerbehandlung (spec 002 FR-103, FR-109, FR-110).
/// </summary>
public sealed partial class StreamSession : IAsyncDisposable
{
    private const string LockFileName = ".lock";

    private readonly Func<IReadOnlyList<string>, IStreamEncoder> _startEncoder;
    private readonly ILoggerFactory _loggers;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Lock _lock = new();
    private StreamSessionState _state = StreamSessionState.Stopped;
    private CancellationTokenSource? _run;
    private IStreamEncoder? _encoder;
    private StreamHttpServer? _server;
    private string? _directory;
    private FileStream? _directoryLock;

    /// <summary>Erzeugt eine gestoppte Sitzung.</summary>
    /// <param name="startEncoder">Startet den Encoder mit der Argumentliste; darf werfen, wenn das nicht gelingt.</param>
    /// <param name="time">Zeitquelle für die Zuschauerzählung.</param>
    /// <param name="loggers">Logger-Fabrik; <c>null</c> = kein Logging.</param>
    public StreamSession(Func<IReadOnlyList<string>, IStreamEncoder> startEncoder, TimeProvider time, ILoggerFactory? loggers = null)
    {
        ArgumentNullException.ThrowIfNull(startEncoder);
        ArgumentNullException.ThrowIfNull(time);
        _startEncoder = startEncoder;
        _loggers = loggers ?? NullLoggerFactory.Instance;
        _logger = _loggers.CreateLogger<StreamSession>();
        Viewers = new ViewerTracker(time);
    }

    /// <summary>Zustand wechselt (auf beliebigem Thread).</summary>
    public event EventHandler<StreamStateChangedEventArgs>? StateChanged;

    /// <summary>Aktueller Zustand.</summary>
    public StreamSessionState State
    {
        get
        {
            lock (_lock)
            {
                return _state;
            }
        }
    }

    /// <summary>Meldung des letzten Fehlschlags; <c>null</c>, solange keiner auftrat.</summary>
    public string? LastError { get; private set; }

    /// <summary>Zuschauer der laufenden Sendung.</summary>
    public ViewerTracker Viewers { get; }

    /// <summary>Gebundener Port der laufenden Sendung; 0, wenn keine läuft.</summary>
    public int Port => _server?.Port ?? 0;

    /// <summary>Arbeitsordner der laufenden Sendung; <c>null</c>, wenn keine läuft.</summary>
    public string? Directory => _directory;

    /// <summary>Frist bis zum ersten Segment, danach gilt der Start als gescheitert.</summary>
    public TimeSpan StartTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Übergibt dem laufenden Server einen neuen Token; ohne laufende Sendung ohne Wirkung.</summary>
    /// <param name="token">Neuer Token.</param>
    public void ChangeToken(string token) => _server?.ChangeToken(token);

    /// <summary>
    /// Löscht verwaiste Arbeitsordner früherer Läufe (beim App-Start). Ordner, deren Sperrdatei eine laufende
    /// Sitzung hält (z. B. einer zweiten Instanz mit eigenem <c>CCTVTRAY_HOME</c>), bleiben unangetastet.
    /// </summary>
    /// <param name="workRoot">Elternordner der Arbeitsordner.</param>
    /// <returns>Anzahl der gelöschten Ordner.</returns>
    public static int DeleteStaleDirectories(string workRoot)
    {
        ArgumentException.ThrowIfNullOrEmpty(workRoot);
        if (!System.IO.Directory.Exists(workRoot))
        {
            return 0;
        }

        var deleted = 0;
        foreach (var dir in System.IO.Directory.EnumerateDirectories(workRoot))
        {
            if (!IsLocked(dir) && TryDelete(dir))
            {
                deleted++;
            }
        }

        return deleted;
    }

    /// <summary>
    /// Startet die Sendung und wartet, bis die Playlist mindestens ein Segment hat (oder der Start scheitert).
    /// Öffnet ffmpeg das Gerät mit Wunschgröße und -bildrate nicht, folgt ein zweiter Versuch ohne beide.
    /// </summary>
    /// <param name="request">Quelle, Encoder, Token, Port und Adressen.</param>
    /// <param name="cancellationToken">Abbruch des Wartens auf den Start.</param>
    /// <returns><see langword="true"/>, wenn die Sitzung live ist.</returns>
    public async Task<bool> StartAsync(StreamSessionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (State != StreamSessionState.Stopped)
            {
                LogIgnored(_logger, "Start", State.ToString());
                return false;
            }

            var run = new CancellationTokenSource();
            lock (_lock)
            {
                _run = run;
            }

            Transition(StreamSessionState.Starting, request.TestSource ? "Testquelle" : null);
            try
            {
                var directory = Path.Combine(request.WorkRoot, Guid.NewGuid().ToString("N"));
                System.IO.Directory.CreateDirectory(directory);
                _directory = directory;
                _directoryLock = new FileStream(Path.Combine(directory, LockFileName), FileMode.Create, FileAccess.ReadWrite, FileShare.None);

                Viewers.Reset();
                _server = new StreamHttpServer(
                    new StreamHttpServerOptions(directory, request.Token, request.Port, request.BindAddresses),
                    Viewers,
                    _loggers.CreateLogger<StreamHttpServer>());
                await _server.StartAsync(cancellationToken).ConfigureAwait(false);

                var options = new FfmpegStreamOptions(request.Encoder, request.Quality, directory)
                {
                    VideoDevice = request.VideoDevice,
                    AudioDevice = request.AudioDevice,
                    TestSource = request.TestSource,
                };
                var (error, exited) = await TryStartEncoderAsync(options, run.Token).ConfigureAwait(false);
                if (error is not null && exited && !request.TestSource && !run.IsCancellationRequested)
                {
                    LogFallback(_logger, error);
                    ClearDirectory(directory);
                    (error, _) = await TryStartEncoderAsync(options with { RequestDeviceFormat = false }, run.Token).ConfigureAwait(false);
                }

                if (run.IsCancellationRequested)
                {
                    // StopAsync wartet auf das Gate und räumt danach auf.
                    return false;
                }

                if (error is not null)
                {
                    await FailAsync(error).ConfigureAwait(false);
                    return false;
                }

                Transition(StreamSessionState.Live, $"Encoder {request.Encoder}, Port {_server.Port}");
                _ = MonitorAsync(_encoder!, run.Token);
                return true;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await FailAsync($"Start fehlgeschlagen: {ex.Message}", ex).ConfigureAwait(false);
                return false;
            }
            catch (OperationCanceledException)
            {
                await FailAsync("Start abgebrochen").ConfigureAwait(false);
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Stoppt die Sendung: Encoder beenden, Port schließen, Arbeitsordner löschen.</summary>
    /// <param name="reason">Anlass für Log und Ereignis, z. B. „Senden stoppen“, „Standby“, „App-Ende“.</param>
    /// <param name="cancellationToken">Abbruch des Wartens auf das Gate.</param>
    /// <returns>Ein Task, der nach dem Aufräumen endet.</returns>
    public async Task StopAsync(string reason, CancellationToken cancellationToken = default)
    {
        CancellationTokenSource? run;
        lock (_lock)
        {
            run = _run;
        }

        // Ein laufender Start bricht sofort ab und gibt das Gate frei.
        await CancelAsync(run).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (State is not (StreamSessionState.Starting or StreamSessionState.Live))
            {
                LogIgnored(_logger, "Stopp (" + reason + ")", State.ToString());
                return;
            }

            Transition(StreamSessionState.Stopping, reason);
            await CleanupAsync().ConfigureAwait(false);
            Transition(StreamSessionState.Stopped, reason);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await StopAsync("Dispose").ConfigureAwait(false);
        _gate.Dispose();
    }

    /// <summary>Startet den Encoder und wartet auf das erste Segment.</summary>
    /// <returns>Fehlermeldung (<c>null</c> = live) und ob der Encoder sich selbst beendet hat.</returns>
    private async Task<(string? Error, bool Exited)> TryStartEncoderAsync(FfmpegStreamOptions options, CancellationToken token)
    {
        var args = FfmpegArguments.Build(options);
        LogEncoderStart(_logger, string.Join(' ', args.Select(Quote)));
        var encoder = _startEncoder(args);
        _encoder = encoder;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(StartTimeout);
        while (true)
        {
            if (HasSegment(options.OutputDirectory))
            {
                return (null, false);
            }

            if (encoder.Exited.IsCompleted)
            {
                var code = await encoder.Exited.ConfigureAwait(false);
                await DisposeEncoderAsync().ConfigureAwait(false);
                return (Describe($"ffmpeg beendet mit Code {code}, bevor ein Segment entstand", encoder.LastError), true);
            }

            try
            {
                await Task.WhenAny(encoder.Exited, Task.Delay(100, timeout.Token)).ConfigureAwait(false);
                timeout.Token.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                var error = Describe($"Kein Segment nach {StartTimeout.TotalSeconds:0.#} s", encoder.LastError);
                await DisposeEncoderAsync().ConfigureAwait(false);
                return (error, false);
            }
            catch (OperationCanceledException)
            {
                return ("Start abgebrochen", false);
            }
        }
    }

    private async Task MonitorAsync(IStreamEncoder encoder, CancellationToken token)
    {
        int code;
        try
        {
            code = await encoder.Exited.WaitAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await _gate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            if (_encoder != encoder || State != StreamSessionState.Live)
            {
                return;
            }

            await FailAsync(Describe($"ffmpeg unerwartet beendet (Code {code})", encoder.LastError)).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // Sitzung wurde während des Wartens entsorgt.
        }
        finally
        {
            ReleaseQuietly();
        }
    }

    /// <summary>Muss mit gehaltenem Gate aufgerufen werden.</summary>
    private async Task FailAsync(string message, Exception? exception = null)
    {
        LastError = message;
        LogFailed(_logger, exception, message);
        Transition(StreamSessionState.Failed, message);
        await CleanupAsync().ConfigureAwait(false);
        Transition(StreamSessionState.Stopped, "aufgeräumt");
    }

    /// <summary>Muss mit gehaltenem Gate aufgerufen werden.</summary>
    private async Task CleanupAsync()
    {
        CancellationTokenSource? run;
        lock (_lock)
        {
            run = _run;
            _run = null;
        }

        await CancelAsync(run).ConfigureAwait(false);
        run?.Dispose();

        await DisposeEncoderAsync().ConfigureAwait(false);

        var server = _server;
        _server = null;
        if (server is not null)
        {
            await server.DisposeAsync().ConfigureAwait(false);
        }

        Viewers.Reset();
        var directory = _directory;
        _directory = null;
        if (_directoryLock is not null)
        {
            await _directoryLock.DisposeAsync().ConfigureAwait(false);
            _directoryLock = null;
        }

        if (directory is not null)
        {
            // ffmpeg kann Dateien kurz nach dem Ende noch halten.
            for (var attempt = 0; attempt < 10 && !TryDelete(directory); attempt++)
            {
                await Task.Delay(100).ConfigureAwait(false);
            }

            if (System.IO.Directory.Exists(directory))
            {
                LogDirectoryKept(_logger, directory);
            }
        }
    }

    private async Task DisposeEncoderAsync()
    {
        var encoder = _encoder;
        _encoder = null;
        if (encoder is null)
        {
            return;
        }

        if (!encoder.Exited.IsCompleted)
        {
            await encoder.StopAsync().ConfigureAwait(false);
        }

        await encoder.DisposeAsync().ConfigureAwait(false);
    }

    private void Transition(StreamSessionState next, string? reason)
    {
        StreamSessionState previous;
        lock (_lock)
        {
            previous = _state;
            if (!StreamSessionTransitions.IsAllowed(previous, next))
            {
                throw new InvalidOperationException($"Zustandswechsel {previous} → {next} ist nicht erlaubt.");
            }

            _state = next;
        }

        LogTransition(_logger, previous.ToString(), next.ToString(), reason ?? "–");
        StateChanged?.Invoke(this, new StreamStateChangedEventArgs(previous, next, reason));
    }

    private void ReleaseQuietly()
    {
        try
        {
            _gate.Release();
        }
        catch (ObjectDisposedException)
        {
            // Sitzung wurde während des Wartens entsorgt.
        }
    }

    private static async Task CancelAsync(CancellationTokenSource? source)
    {
        if (source is null)
        {
            return;
        }

        try
        {
            await source.CancelAsync().ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // Bereits aufgeräumt.
        }
    }

    /// <summary>Playlist existiert und nennt mindestens ein Segment.</summary>
    private static bool HasSegment(string directory)
    {
        try
        {
            using var stream = new FileStream(
                Path.Combine(directory, FfmpegArguments.PlaylistName),
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                if (!line.StartsWith('#') && line.TrimEnd().EndsWith(".ts", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void ClearDirectory(string directory)
    {
        foreach (var file in System.IO.Directory.EnumerateFiles(directory))
        {
            try
            {
                File.Delete(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Der zweite Versuch überschreibt die Dateien ohnehin.
            }
        }
    }

    private static bool IsLocked(string directory)
    {
        var path = Path.Combine(directory, LockFileName);
        try
        {
            using var probe = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    private static bool TryDelete(string directory)
    {
        try
        {
            if (System.IO.Directory.Exists(directory))
            {
                System.IO.Directory.Delete(directory, recursive: true);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string Describe(string message, string? detail) =>
        string.IsNullOrWhiteSpace(detail) ? message : $"{message}: {detail}";

    private static string Quote(string arg) => arg.Contains(' ', StringComparison.Ordinal) ? $"\"{arg}\"" : arg;

    [LoggerMessage(Level = LogLevel.Information, Message = "Sendung: {Previous} → {Current} ({Reason})")]
    private static partial void LogTransition(ILogger logger, string previous, string current, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Sendung: starte ffmpeg {Arguments}")]
    private static partial void LogEncoderStart(ILogger logger, string arguments);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sendung: erster Versuch gescheitert ({Error}), zweiter Versuch ohne -video_size/-framerate")]
    private static partial void LogFallback(ILogger logger, string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Sendung fehlgeschlagen: {Message}")]
    private static partial void LogFailed(ILogger logger, Exception? exception, string message);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sendung: {Action} ignoriert, Zustand {State}")]
    private static partial void LogIgnored(ILogger logger, string action, string state);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sendung: Arbeitsordner {Directory} konnte nicht gelöscht werden")]
    private static partial void LogDirectoryKept(ILogger logger, string directory);
}
