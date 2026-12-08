using System.Diagnostics;
using System.Text;
using CctvTray.Core.Streaming;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Streaming;

/// <summary>Listet Webcams und Mikrofone über <c>ffmpeg -list_devices true -f dshow</c> auf.</summary>
public sealed class DeviceCatalog
{
    /// <summary>Höchstdauer eines ffmpeg-Aufrufs.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly ILogger<DeviceCatalog> _logger;

    /// <summary>Erzeugt den Katalog.</summary>
    /// <param name="logger">Logger.</param>
    public DeviceCatalog(ILogger<DeviceCatalog> logger)
    {
        _logger = logger;
    }

    /// <summary>Fragt die DirectShow-Geräte ab.</summary>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Gefundene Geräte; leer, wenn ffmpeg fehlt, scheitert oder das Zeitlimit überschreitet.</returns>
    public async Task<IReadOnlyList<CaptureDevice>> ListAsync(CancellationToken cancellationToken = default)
    {
        var ffmpeg = FfmpegLocator.TryFind();
        if (ffmpeg is null)
        {
            _logger.LogWarning("Geräteliste: ffmpeg fehlt unter {Path}", FfmpegLocator.ExpectedPath);
            return [];
        }

        var start = new ProcessStartInfo(ffmpeg)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            StandardErrorEncoding = Encoding.UTF8,
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var arg in new[] { "-hide_banner", "-list_devices", "true", "-f", "dshow", "-i", "dummy" })
        {
            start.ArgumentList.Add(arg);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        using var process = new Process { StartInfo = start };
        try
        {
            process.Start();
            var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
            var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            var devices = DshowDeviceListParser.Parse(await stderr + "\n" + await stdout);
            _logger.LogDebug("Geräteliste: {Count} Geräte", devices.Count);
            return devices;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Geräteliste: ffmpeg antwortet nicht innerhalb von {Seconds} s", Timeout.TotalSeconds);
            Kill(process);
            return [];
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _logger.LogError(ex, "Geräteliste: ffmpeg konnte nicht gestartet werden");
            return [];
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
}
