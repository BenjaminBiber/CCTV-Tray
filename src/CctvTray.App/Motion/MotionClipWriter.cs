using System.Diagnostics;
using System.IO;
using CctvTray.App.Platform;
using CctvTray.Core.Motion;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Motion;

/// <summary>
/// Setzt den Clip eines Bewegungsereignisses ohne Neukodierung zu einer MP4 zusammen (specs/003 plan.md ›
/// Clip-Aufzeichnung): ffmpeg <c>-c copy -an -movflags +faststart</c> liest Init-Segment (bei fMP4) und Segmente von
/// stdin, schreibt eine Zwischendatei und benennt sie erst bei Erfolg um. Je Kamera eine Instanz; es läuft höchstens
/// ein Remux zur selben Zeit. ffmpeg läuft im <see cref="JobObject"/> der App.
/// </summary>
public sealed class MotionClipWriter
{
    /// <summary>Höchstdauer eines Remux.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly string _ffmpegPath;
    private readonly JobObject _job;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Erzeugt den Schreiber.</summary>
    /// <param name="ffmpegPath">Pfad zu <c>ffmpeg.exe</c>.</param>
    /// <param name="job">Job-Objekt der App.</param>
    /// <param name="logger">Logger.</param>
    public MotionClipWriter(string ffmpegPath, JobObject job, ILogger logger)
    {
        _ffmpegPath = ffmpegPath;
        _job = job;
        _logger = logger;
    }

    /// <summary>Schreibt den Clip; wartet, solange für diese Kamera noch ein Remux läuft.</summary>
    /// <param name="clip">Segmente des Clips.</param>
    /// <param name="clipPath">Zieldatei (<c>.mp4</c>).</param>
    /// <param name="camera">Kameraname für das Log.</param>
    /// <returns><c>true</c>, wenn die Datei geschrieben wurde; Fehler stehen im Log.</returns>
    public async Task<bool> WriteAsync(ClipSegments clip, string clipPath, string camera)
    {
        ArgumentNullException.ThrowIfNull(clip);
        await _gate.WaitAsync().ConfigureAwait(false);
        var part = clipPath + ".part";
        var watch = Stopwatch.StartNew();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(clipPath)!);
            var (code, error) = await RunAsync(clip, part).ConfigureAwait(false);
            if (code != 0 || !File.Exists(part) || new FileInfo(part).Length == 0)
            {
                LogFailed(_logger, camera, clipPath, $"Code {code}: {(error.Length > 300 ? error[..300] : error)}");
                return false;
            }

            File.Move(part, clipPath, overwrite: true);
            LogWritten(_logger, camera, clipPath, clip.Segments.Count, clip.Duration.TotalSeconds, new FileInfo(clipPath).Length, watch.ElapsedMilliseconds);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            LogFailed(_logger, camera, clipPath, ex.Message);
            return false;
        }
        finally
        {
            TryDelete(part);
            _gate.Release();
        }
    }

    private async Task<(int Code, string Error)> RunAsync(ClipSegments clip, string part)
    {
        var start = new ProcessStartInfo(_ffmpegPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = false,
            RedirectStandardError = true,
        };
        foreach (var arg in MotionFfmpegArguments.Remux(part, clip.IsFragmentedMp4))
        {
            start.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = start };
        process.Start();
        try
        {
            _job.Assign(process);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            _logger.LogWarning(ex, "Clip: ffmpeg nicht im Job-Objekt");
        }

        var stderr = process.StandardError.ReadToEndAsync();
        try
        {
            var stdin = process.StandardInput.BaseStream;
            if (clip.IsFragmentedMp4)
            {
                await stdin.WriteAsync(clip.Init).ConfigureAwait(false);
            }

            foreach (var segment in clip.Segments)
            {
                await stdin.WriteAsync(segment.Bytes).ConfigureAwait(false);
            }

            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // ffmpeg ist abgebrochen; der Exit-Code entscheidet.
        }

        using var timeout = new CancellationTokenSource(Timeout);
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            return (-1, $"nach {Timeout.TotalSeconds} s abgebrochen");
        }

        return (process.ExitCode, (await stderr.ConfigureAwait(false)).Trim());
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Bleibt liegen; der nächste Clip derselben Sekunde überschreibt sie.
        }
        catch (UnauthorizedAccessException)
        {
            // Wie oben.
        }
    }

    // Kein [LoggerMessage]: Der Generator läuft im WPF-Hilfsprojekt (*_wpftmp.csproj) ab SDK 10.0.4xx doppelt (CS0757/CS0102).
    private static void LogWritten(ILogger logger, string camera, string path, int segments, double seconds, long bytes, long milliseconds) =>
        logger.LogInformation(
            "Bewegung {Camera}: Clip {Path} geschrieben ({Segments} Segmente, {Seconds:0.0} s, {Bytes} B, Remux {Milliseconds} ms)",
            camera, path, segments, seconds, bytes, milliseconds);

    private static void LogFailed(ILogger logger, string camera, string path, string error) =>
        logger.LogWarning("Bewegung {Camera}: Clip {Path} fehlgeschlagen, Ereignis bleibt mit Standbild ({Error})", camera, path, error);
}
