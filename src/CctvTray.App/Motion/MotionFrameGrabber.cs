using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using CctvTray.App.Platform;
using CctvTray.App.Streaming;
using CctvTray.Core.Motion;
using CctvTray.Core.Playback;
using CctvTray.Core.Settings;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Motion;

/// <summary>
/// Dekodiert ein Einzelbild aus einem gehaltenen Segment mit einem kurzen ffmpeg-Aufruf: volle Auflösung als JPEG
/// (<c>-q:v 3</c>) und ein Vorschaubild mit 320 px Breite, beides Rohbild ohne Effekte (FR-208, FR-210).
/// Liefert auch das aktuelle Bild einer Kamera für den Zonen-Editor (<see cref="GrabCurrentFrameAsync"/>).
/// </summary>
public sealed class MotionFrameGrabber
{
    /// <summary>Höchstdauer eines Aufrufs.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly JobObject _job;
    private readonly SettingsStore _settings;
    private readonly StreamProxy _proxy;
    private readonly TimeProvider _time;
    private readonly ILogger<MotionFrameGrabber> _logger;
    private readonly ConcurrentDictionary<Guid, Func<HlsSegment?>> _sources = new();

    /// <summary>Erzeugt den Grabber.</summary>
    /// <param name="job">Job-Objekt, in dem ffmpeg läuft.</param>
    /// <param name="settings">Settings (Adresse einer Kamera ohne laufende Pipeline).</param>
    /// <param name="proxy">Proxy der Wiedergabe.</param>
    /// <param name="time">Zeitquelle.</param>
    /// <param name="logger">Logger.</param>
    public MotionFrameGrabber(JobObject job, SettingsStore settings, StreamProxy proxy, TimeProvider time, ILogger<MotionFrameGrabber> logger)
    {
        _job = job;
        _settings = settings;
        _proxy = proxy;
        _time = time;
        _logger = logger;
    }

    /// <summary>Meldet die Segmentquelle einer laufenden Pipeline an (letztes geladenes Segment).</summary>
    /// <param name="cameraId">Kamera.</param>
    /// <param name="latest">Liefert das zuletzt geladene Segment.</param>
    public void Register(Guid cameraId, Func<HlsSegment?> latest) => _sources[cameraId] = latest;

    /// <summary>Meldet die Segmentquelle wieder ab.</summary>
    /// <param name="cameraId">Kamera.</param>
    public void Unregister(Guid cameraId) => _sources.TryRemove(cameraId, out _);

    /// <summary>Schreibt Bild und Vorschaubild einer Stelle im Segment.</summary>
    /// <param name="ffmpegPath">Pfad zu <c>ffmpeg.exe</c>.</param>
    /// <param name="segment">Gehaltenes Segment (MPEG-TS oder MP4-Fragment mit Init-Segment).</param>
    /// <param name="offset">Stelle ab Segmentbeginn.</param>
    /// <param name="imagePath">Zieldatei in voller Auflösung.</param>
    /// <param name="thumbnailPath">Zieldatei des Vorschaubilds oder <c>null</c>.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns><c>true</c>, wenn das Bild geschrieben wurde.</returns>
    public async Task<bool> GrabAsync(
        string ffmpegPath,
        HlsSegment segment,
        TimeSpan offset,
        string imagePath,
        string? thumbnailPath,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(imagePath)!);
        var start = new ProcessStartInfo(ffmpegPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = false,
            RedirectStandardError = true,
        };
        ArgumentNullException.ThrowIfNull(segment);
        foreach (var arg in MotionFfmpegArguments.Grab(offset, imagePath, thumbnailPath, segment.IsFragmentedMp4))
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
            _logger.LogWarning(ex, "Bildaufnahme: ffmpeg nicht im Job-Objekt");
        }

        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        try
        {
            var stdin = process.StandardInput.BaseStream;
            await stdin.WriteAsync(segment.Init, cancellationToken).ConfigureAwait(false);
            await stdin.WriteAsync(segment.Bytes, cancellationToken).ConfigureAwait(false);
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // ffmpeg hat genug gelesen oder ist abgebrochen; der Exit-Code entscheidet.
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            _logger.LogWarning("Bildaufnahme: ffmpeg nach {Seconds} s abgebrochen", Timeout.TotalSeconds);
            return false;
        }

        var error = (await stderr.ConfigureAwait(false)).Trim();
        if (process.ExitCode != 0 || !File.Exists(imagePath))
        {
            _logger.LogWarning("Bildaufnahme fehlgeschlagen (Code {Code}): {Error}", process.ExitCode, error.Length > 300 ? error[..300] : error);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Aktuelles Bild einer Kamera in voller Auflösung als JPEG, z. B. als Hintergrund des Zonen-Editors. Nutzt das
    /// letzte Segment der laufenden Pipeline, sonst lädt es ein Segment über den Proxy.
    /// </summary>
    /// <param name="cameraId">Kamera.</param>
    /// <param name="streamUrl">Adresse, falls keine Pipeline läuft (z. B. im Dialog geändert); <c>null</c> = aus den Settings.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>JPEG-Bytes oder <c>null</c> (kein ffmpeg, Kamera unbekannt oder offline).</returns>
    public async Task<byte[]?> GrabCurrentFrameAsync(Guid cameraId, Uri? streamUrl = null, CancellationToken cancellationToken = default)
    {
        var ffmpeg = FfmpegLocator.TryFind();
        if (ffmpeg is null)
        {
            return null;
        }

        var segment = _sources.TryGetValue(cameraId, out var latest) ? latest() : null;
        segment ??= await FetchOneAsync(cameraId, streamUrl, cancellationToken).ConfigureAwait(false);
        if (segment is null)
        {
            return null;
        }

        var file = Path.Combine(Path.GetTempPath(), $"cctvtray-zone-{Guid.NewGuid():N}.jpg");
        try
        {
            return await GrabAsync(ffmpeg, segment, TimeSpan.Zero, file, null, cancellationToken).ConfigureAwait(false)
                ? await File.ReadAllBytesAsync(file, cancellationToken).ConfigureAwait(false)
                : null;
        }
        finally
        {
            File.Delete(file);
        }
    }

    private async Task<HlsSegment?> FetchOneAsync(Guid cameraId, Uri? streamUrl, CancellationToken cancellationToken)
    {
        var url = streamUrl;
        if (url is null)
        {
            var camera = _settings.Current.Cameras.FirstOrDefault(c => c.Id == cameraId);
            if (camera is null || !Uri.TryCreate(camera.StreamUrl, UriKind.Absolute, out url))
            {
                return null;
            }
        }

        using var lease = _proxy.Whitelist.AllowTemporarily(url);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var fetcher = new HlsSegmentFetcher(_proxy, _time);
        await foreach (var result in fetcher.ReadAsync(url, timeout.Token).ConfigureAwait(false))
        {
            if (result.Segment is { } segment)
            {
                return segment;
            }
        }

        return null;
    }
}
