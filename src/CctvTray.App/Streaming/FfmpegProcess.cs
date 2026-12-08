using System.Diagnostics;
using System.IO;
using System.Text;
using CctvTray.App.Platform;
using CctvTray.Core.Streaming;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Streaming;

/// <summary>
/// ffmpeg als Encoder einer Sendung: läuft im <see cref="JobObject"/>, stoppt per <c>q</c> auf stdin und nach
/// <see cref="StopGrace"/> per Kill; stderr landet gekürzt und rate-limitiert im Log.
/// </summary>
public sealed class FfmpegProcess : IStreamEncoder
{
    /// <summary>Frist zwischen <c>q</c> und Kill.</summary>
    public static readonly TimeSpan StopGrace = TimeSpan.FromSeconds(2);

    private const int RecentLines = 3;

    private readonly Process _process;
    private readonly ILogger _logger;
    private readonly LogLineThrottle _throttle;
    private readonly Queue<string> _recent = new();
    private readonly Lock _lock = new();

    private FfmpegProcess(Process process, ILogger logger, TimeProvider time)
    {
        _process = process;
        _logger = logger;
        _throttle = new LogLineThrottle(time);
        // Alle Fortsetzungen laufen ohne SynchronizationContext: beim App-Ende pumpt der Dispatcher nicht mehr.
        var stderr = Task.Run(PumpStderrAsync);
        Exited = Task.Run(() => WaitForExitAsync(stderr));
    }

    /// <inheritdoc />
    public Task<int> Exited { get; }

    /// <summary>Prozess-ID (für Log und Prüfskripte).</summary>
    public int ProcessId => _process.Id;

    /// <inheritdoc />
    public string? LastError
    {
        get
        {
            lock (_lock)
            {
                return _recent.Count == 0 ? null : string.Join(" | ", _recent);
            }
        }
    }

    /// <summary>Startet ffmpeg und ordnet es dem Job-Objekt zu.</summary>
    /// <param name="ffmpegPath">Pfad zu <c>ffmpeg.exe</c>.</param>
    /// <param name="arguments">Argumentliste (<see cref="FfmpegArguments"/>).</param>
    /// <param name="job">Job-Objekt der App.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="time">Zeitquelle für das Rate-Limit.</param>
    /// <returns>Der laufende Prozess.</returns>
    public static FfmpegProcess Start(string ffmpegPath, IReadOnlyList<string> arguments, JobObject job, ILogger logger, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(job);
        var start = new ProcessStartInfo(ffmpegPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            RedirectStandardOutput = false,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var arg in arguments)
        {
            start.ArgumentList.Add(arg);
        }

        var process = new Process { StartInfo = start };
        process.Start();
        try
        {
            job.Assign(process);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            // Ohne Job läuft ffmpeg trotzdem; es wird dann nur beim regulären Stopp beendet.
            LogJobFailed(logger, ex);
        }

        LogStarted(logger, process.Id);
        return new FfmpegProcess(process, logger, time);
    }

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (Exited.IsCompleted)
        {
            return;
        }

        try
        {
            await _process.StandardInput.WriteAsync("q".AsMemory(), cancellationToken).ConfigureAwait(false);
            await _process.StandardInput.FlushAsync(cancellationToken).ConfigureAwait(false);
            _process.StandardInput.Close();
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // stdin ist schon zu, weil ffmpeg gerade endet.
        }

        try
        {
            await Exited.WaitAsync(StopGrace, cancellationToken).ConfigureAwait(false);
            return;
        }
        catch (TimeoutException)
        {
            LogKill(_logger, _process.Id, StopGrace.TotalSeconds);
        }

        try
        {
            _process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // Inzwischen beendet.
        }

        await Exited.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (!Exited.IsCompleted)
        {
            await StopAsync().ConfigureAwait(false);
        }

        _process.Dispose();
    }

    private async Task PumpStderrAsync()
    {
        try
        {
            string? line;
            while ((line = await _process.StandardError.ReadLineAsync().ConfigureAwait(false)) is not null)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                lock (_lock)
                {
                    _recent.Enqueue(LogLineThrottle.Shorten(line.Trim(), 300));
                    while (_recent.Count > RecentLines)
                    {
                        _recent.Dequeue();
                    }
                }

                var text = _throttle.Next(line);
                if (text is not null)
                {
                    LogStderr(_logger, text);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // Pipe geschlossen.
        }
    }

    private async Task<int> WaitForExitAsync(Task stderr)
    {
        await _process.WaitForExitAsync().ConfigureAwait(false);
        await stderr.WaitAsync(TimeSpan.FromSeconds(1)).ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
        var code = _process.ExitCode;
        LogExited(_logger, _process.Id, code);
        return code;
    }

    // Kein [LoggerMessage]: Der Generator läuft im WPF-Hilfsprojekt (*_wpftmp.csproj) ab SDK 10.0.4xx doppelt (CS0757/CS0102).
    private static void LogStarted(ILogger logger, int processId) =>
        logger.LogInformation("ffmpeg gestartet (PID {ProcessId})", processId);

    private static void LogExited(ILogger logger, int processId, int exitCode) =>
        logger.LogInformation("ffmpeg beendet (PID {ProcessId}, Code {ExitCode})", processId, exitCode);

    private static void LogStderr(ILogger logger, string line) =>
        logger.LogWarning("ffmpeg: {Line}", line);

    private static void LogKill(ILogger logger, int processId, double seconds) =>
        logger.LogWarning("ffmpeg (PID {ProcessId}) reagiert {Seconds} s nicht auf q, wird beendet", processId, seconds);

    private static void LogJobFailed(ILogger logger, Exception exception) =>
        logger.LogError(exception, "ffmpeg konnte nicht dem Job-Objekt zugeordnet werden");
}
