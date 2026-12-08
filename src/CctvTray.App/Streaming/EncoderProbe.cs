using System.Diagnostics;
using System.Text;
using CctvTray.Core.Streaming;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Streaming;

/// <summary>
/// Ermittelt den H.264-Encoder: <c>ffmpeg -encoders</c> lesen, Kandidaten per 1-s-lavfi-Probe prüfen
/// (<see cref="EncoderSelector"/>). Ein Ergebnis gilt für den ganzen App-Lauf.
/// </summary>
public sealed class EncoderProbe
{
    /// <summary>Höchstdauer eines einzelnen ffmpeg-Aufrufs.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly ILogger<EncoderProbe> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _done;
    private string? _encoder;

    /// <summary>Erzeugt die Probe.</summary>
    /// <param name="logger">Logger.</param>
    public EncoderProbe(ILogger<EncoderProbe> logger)
    {
        _logger = logger;
    }

    /// <summary>Liefert den Encoder; beim ersten Aufruf wird geprüft, danach aus dem Cache.</summary>
    /// <param name="ffmpegPath">Pfad zu <c>ffmpeg.exe</c>.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Encoder-Name oder <c>null</c>, wenn keiner läuft.</returns>
    public async Task<string?> GetAsync(string ffmpegPath, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_done)
            {
                return _encoder;
            }

            var watch = Stopwatch.StartNew();
            var (_, encoders) = await RunAsync(ffmpegPath, ["-hide_banner", "-encoders"], cancellationToken);
            var available = EncoderSelector.ParseEncoders(encoders);
            LogAvailable(_logger, string.Join(", ", EncoderSelector.Order(available)));
            _encoder = await EncoderSelector.SelectAsync(available, async (encoder, token) =>
            {
                var (code, _) = await RunAsync(ffmpegPath, FfmpegArguments.BuildEncoderProbe(encoder), token);
                LogProbe(_logger, encoder, code);
                return code == 0;
            }, cancellationToken);
            _done = true;
            LogSelected(_logger, _encoder ?? "keiner", watch.ElapsedMilliseconds);
            return _encoder;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<(int ExitCode, string Output)> RunAsync(string ffmpegPath, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(ffmpegPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var arg in arguments)
        {
            start.ArgumentList.Add(arg);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        using var process = new Process { StartInfo = start };
        try
        {
            process.Start();
            var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            var output = await stdout;
            await stderr;
            return (process.ExitCode, output);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogTimeout(_logger, arguments.Count > 0 ? string.Join(' ', arguments) : "", Timeout.TotalSeconds);
            Kill(process);
            return (-1, "");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            LogStartFailed(_logger, ex);
            return (-1, "");
        }
        finally
        {
            if (cancellationToken.IsCancellationRequested)
            {
                Kill(process);
            }
        }
    }

    private static void Kill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
            // Prozess ist bereits beendet oder wurde nie gestartet.
        }
    }

    // Kein [LoggerMessage]: Der Generator läuft im WPF-Hilfsprojekt (*_wpftmp.csproj) ab SDK 10.0.4xx doppelt (CS0757/CS0102).
    private static void LogAvailable(ILogger logger, string encoders) =>
        logger.LogInformation("Encoder-Wahl: verfügbar {Encoders}", encoders);

    private static void LogProbe(ILogger logger, string encoder, int exitCode) =>
        logger.LogInformation("Encoder-Wahl: Probe {Encoder} → Code {ExitCode}", encoder, exitCode);

    private static void LogSelected(ILogger logger, string encoder, long milliseconds) =>
        logger.LogInformation("Encoder-Wahl: {Encoder} ({Milliseconds} ms)", encoder, milliseconds);

    private static void LogTimeout(ILogger logger, string arguments, double seconds) =>
        logger.LogWarning("Encoder-Wahl: ffmpeg {Arguments} antwortet nicht innerhalb von {Seconds} s", arguments, seconds);

    private static void LogStartFailed(ILogger logger, Exception exception) =>
        logger.LogError(exception, "Encoder-Wahl: ffmpeg konnte nicht gestartet werden");
}
