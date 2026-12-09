using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using CctvTray.App.Platform;
using CctvTray.Core.Motion;
using CctvTray.Core.Streaming;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Motion;

/// <summary>
/// Langlaufender ffmpeg-Dekoder einer Kamera (specs/003 plan.md › Dekodierung): Segmente gehen nach stdin,
/// auf stdout kommen Grau-Frames zu je <see cref="MotionDetector.FrameSize"/> Bytes. Läuft im <see cref="JobObject"/>
/// der App; stderr landet gekürzt und rate-limitiert im Log.
/// </summary>
public sealed class MotionDecoderProcess : IAsyncDisposable
{
    /// <summary>Frist zwischen Schließen von stdin und Kill beim Stoppen.</summary>
    public static readonly TimeSpan StopGrace = TimeSpan.FromSeconds(1);

    private readonly Process _process;
    private readonly ILogger _logger;
    private readonly LogLineThrottle _throttle;
    private readonly string _camera;
    private int _stdinClosed;

    private MotionDecoderProcess(Process process, ILogger logger, TimeProvider time, string camera)
    {
        _process = process;
        _logger = logger;
        _camera = camera;
        _throttle = new LogLineThrottle(time);
        var stderr = Task.Run(PumpStderrAsync);
        Exited = Task.Run(() => WaitForExitAsync(stderr));
    }

    /// <summary>Endet mit dem Exit-Code, sobald ffmpeg beendet ist.</summary>
    public Task<int> Exited { get; }

    /// <summary>Prozess-ID (für Log und Prüfskripte).</summary>
    public int ProcessId => _process.Id;

    /// <summary>Startet den Dekoder und ordnet ihn dem Job-Objekt zu.</summary>
    /// <param name="ffmpegPath">Pfad zu <c>ffmpeg.exe</c>.</param>
    /// <param name="job">Job-Objekt der App.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="time">Zeitquelle für das Rate-Limit.</param>
    /// <param name="camera">Kameraname für das Log.</param>
    /// <param name="fragmentedMp4"><c>true</c> für fragmentiertes MP4 (zuerst das Init-Segment schreiben), sonst MPEG-TS.</param>
    /// <returns>Der laufende Dekoder.</returns>
    public static MotionDecoderProcess Start(string ffmpegPath, JobObject job, ILogger logger, TimeProvider time, string camera, bool fragmentedMp4)
    {
        ArgumentNullException.ThrowIfNull(job);
        var start = new ProcessStartInfo(ffmpegPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var arg in MotionFfmpegArguments.Decoder(fragmentedMp4))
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
            LogJobFailed(logger, ex);
        }

        LogStarted(logger, camera, process.Id, fragmentedMp4 ? "fMP4" : "MPEG-TS");
        return new MotionDecoderProcess(process, logger, time, camera);
    }

    /// <summary>Schreibt ein Segment nach stdin.</summary>
    /// <param name="bytes">MPEG-TS-Daten.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns><c>false</c>, wenn ffmpeg nicht mehr liest (beendet oder abgestürzt) oder abgebrochen wurde.</returns>
    public async Task<bool> WriteAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        try
        {
            var stdin = _process.StandardInput.BaseStream;
            await stdin.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
            await stdin.FlushAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException or OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>
    /// Liest die Frames von stdout, bis ffmpeg endet oder der Token abbricht. Der gelieferte Puffer wird für den
    /// nächsten Frame wiederverwendet.
    /// </summary>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Frames zu je <see cref="MotionDetector.FrameSize"/> Bytes.</returns>
    public async IAsyncEnumerable<ReadOnlyMemory<byte>> ReadFramesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var buffer = new byte[MotionDetector.FrameSize];
        var stdout = _process.StandardOutput.BaseStream;
        while (!cancellationToken.IsCancellationRequested)
        {
            int read;
            try
            {
                read = await stdout.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException)
            {
                yield break;
            }

            if (read < buffer.Length)
            {
                yield break;
            }

            yield return buffer;
        }
    }

    /// <summary>Schließt stdin, wartet <see cref="StopGrace"/> und beendet ffmpeg notfalls hart.</summary>
    /// <returns>Abschluss.</returns>
    public async ValueTask DisposeAsync()
    {
        CloseInput();
        try
        {
            await Exited.WaitAsync(StopGrace).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            try
            {
                _process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // Inzwischen beendet.
            }

            await Exited.ConfigureAwait(false);
        }

        _process.Dispose();
    }

    private void CloseInput()
    {
        if (Interlocked.Exchange(ref _stdinClosed, 1) != 0)
        {
            return;
        }

        try
        {
            _process.StandardInput.Close();
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // ffmpeg endet gerade.
        }
    }

    private async Task PumpStderrAsync()
    {
        try
        {
            string? line;
            while ((line = await _process.StandardError.ReadLineAsync().ConfigureAwait(false)) is not null)
            {
                if (!string.IsNullOrWhiteSpace(line) && _throttle.Next(line) is { } text)
                {
                    LogStderr(_logger, _camera, text);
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
        LogExited(_logger, _camera, _process.Id, code);
        return code;
    }

    // Kein [LoggerMessage]: Der Generator läuft im WPF-Hilfsprojekt (*_wpftmp.csproj) ab SDK 10.0.4xx doppelt (CS0757/CS0102).
    private static void LogStarted(ILogger logger, string camera, int processId, string format) =>
        logger.LogInformation("Bewegung {Camera}: Dekoder gestartet (PID {ProcessId}, {Format})", camera, processId, format);

    private static void LogExited(ILogger logger, string camera, int processId, int exitCode) =>
        logger.LogInformation("Bewegung {Camera}: Dekoder beendet (PID {ProcessId}, Code {ExitCode})", camera, processId, exitCode);

    private static void LogStderr(ILogger logger, string camera, string line) =>
        logger.LogWarning("Bewegung {Camera}: ffmpeg: {Line}", camera, line);

    private static void LogJobFailed(ILogger logger, Exception exception) =>
        logger.LogError(exception, "Dekoder konnte nicht dem Job-Objekt zugeordnet werden");
}
