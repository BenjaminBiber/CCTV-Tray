using System.Diagnostics;
using System.Globalization;
using System.IO;
using CctvTray.App.Platform;
using CctvTray.Core.Motion;
using CctvTray.Core.Playback;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Motion;

/// <summary>
/// Analyse-Pipeline einer Kamera: <see cref="HlsSegmentFetcher"/> → <see cref="MotionDecoderProcess"/> →
/// <see cref="MotionDetector"/>; bei Beginn einer Bewegung Ereignisbild und Eintrag im <see cref="MotionEventStore"/>.
/// Fehler (Offline-Kamera, abgestürzter Dekoder) führen nach <see cref="MotionBackoff"/> zum Neustart und erzeugen
/// kein Ereignis; Ausnahmen verlassen die Pipeline nie (FR-211).
/// </summary>
public sealed class MotionPipeline : IAsyncDisposable
{
    /// <summary>Ab dieser Laufzeit gilt ein Lauf als stabil und der Backoff beginnt von vorn.</summary>
    public static readonly TimeSpan StableRun = TimeSpan.FromSeconds(60);

    private volatile MotionTarget _target;
    private readonly string _ffmpegPath;
    private readonly StreamProxy _proxy;
    private readonly JobObject _job;
    private readonly MotionFrameGrabber _grabber;
    private readonly MotionEventStore _store;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly ILogger _decoderLogger;
    private readonly Func<Guid, string?> _nameOf;
    private readonly Action<MotionChangedEventArgs> _changed;
    private readonly Action<MotionEvent> _stored;
    private readonly SegmentTimeline _timeline = new();
    private readonly ClipPlanner _clips = new();
    private readonly MotionClipWriter _clipWriter;
    private readonly List<Task> _remuxes = [];
    private readonly Lock _remuxLock = new();
    private readonly MotionEventTracker _tracker;
    private readonly MotionDetector _detector;
    private readonly CancellationTokenSource _cts = new();
    private volatile MotionClipJob? _clipJob;
    private Task _run = Task.CompletedTask;
    private long? _lastSequence;
    private volatile bool _stoppingDecoder;
    private volatile bool _decoderCrashed;
    private long _frames;

    /// <summary>Erzeugt die Pipeline; sie läuft erst nach <see cref="Start"/>.</summary>
    /// <param name="target">Kamera und Erkennungswerte.</param>
    /// <param name="ffmpegPath">Pfad zu <c>ffmpeg.exe</c>.</param>
    /// <param name="proxy">Proxy der Wiedergabe.</param>
    /// <param name="job">Job-Objekt für ffmpeg.</param>
    /// <param name="grabber">Ereignisbilder.</param>
    /// <param name="store">Ereignisspeicher.</param>
    /// <param name="time">Zeitquelle.</param>
    /// <param name="loggers">Logger-Fabrik.</param>
    /// <param name="nameOf">Aktueller Kameraname zur ID.</param>
    /// <param name="changed">Meldet Beginn und Ende einer Bewegung.</param>
    /// <param name="stored">Meldet einen neuen oder abgeschlossenen Eintrag im Speicher.</param>
    public MotionPipeline(
        MotionTarget target,
        string ffmpegPath,
        StreamProxy proxy,
        JobObject job,
        MotionFrameGrabber grabber,
        MotionEventStore store,
        TimeProvider time,
        ILoggerFactory loggers,
        Func<Guid, string?> nameOf,
        Action<MotionChangedEventArgs> changed,
        Action<MotionEvent> stored)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(loggers);
        _target = target;
        _ffmpegPath = ffmpegPath;
        _proxy = proxy;
        _job = job;
        _grabber = grabber;
        _store = store;
        _time = time;
        _logger = loggers.CreateLogger<MotionPipeline>();
        _decoderLogger = loggers.CreateLogger<MotionDecoderProcess>();
        _nameOf = nameOf;
        _changed = changed;
        _stored = stored;
        _clipWriter = new MotionClipWriter(ffmpegPath, job, loggers.CreateLogger<MotionClipWriter>());
        _tracker = new MotionEventTracker(target.CameraId);
        _detector = new MotionDetector(target.Sensitivity, new ZoneMask(target.IgnoreZones));
    }

    /// <summary>Kamera und Erkennungswerte, mit denen die Pipeline läuft.</summary>
    public MotionTarget Target => _target;

    /// <summary>Startet die Pipeline im Hintergrund.</summary>
    public void Start()
    {
        LogStarting(_logger, _target.Name, _detector.Profile.PixelThreshold, _detector.Profile.MinAreaFraction, _target.IgnoreZones.Count);
        _run = Task.Run(() => RunAsync(_cts.Token));
    }

    /// <summary>
    /// Übernimmt Empfindlichkeit und Ignorier-Zonen ohne Neustart: Der Detektor bekommt die neue Maske, Dekoder und
    /// Hintergrundmodell laufen weiter (Zonen-Editor, specs/003 US3).
    /// </summary>
    /// <param name="target">Neues Ziel derselben Kamera mit derselben Adresse.</param>
    public void Reconfigure(MotionTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        _detector.Configure(target.Sensitivity, new ZoneMask(target.IgnoreZones));
        _target = target;
        LogReconfigured(_logger, target.Name, _detector.Profile.PixelThreshold, _detector.Profile.MinAreaFraction, target.IgnoreZones.Count);
    }

    /// <summary>Stoppt die Pipeline samt Dekoder, schließt ein offenes Ereignis und wartet auf laufende Clips.</summary>
    /// <returns>Abschluss.</returns>
    public async ValueTask DisposeAsync()
    {
        var watch = Stopwatch.StartNew();
        await _cts.CancelAsync().ConfigureAwait(false);
        await _run.ConfigureAwait(false);
        _cts.Dispose();
        LogStopped(_logger, _target.Name, watch.ElapsedMilliseconds);

        Task[] pending;
        lock (_remuxLock)
        {
            pending = [.. _remuxes];
        }

        await Task.WhenAll(pending).ConfigureAwait(false);
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        using var lease = _proxy.Whitelist.AllowTemporarily(_target.StreamUrl);
        _grabber.Register(_target.CameraId, () => _timeline.Latest);
        var backoff = new MotionBackoff();
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var started = _time.GetTimestamp();
                string reason;
                try
                {
                    reason = await RunOnceAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    reason = ex.GetType().Name;
                    LogFailed(_logger, ex, _target.Name);
                }

                await EndOpenEventAsync().ConfigureAwait(false);
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                if (_time.GetElapsedTime(started) >= StableRun)
                {
                    backoff.Reset();
                }

                var delay = backoff.Next();
                LogInterrupted(_logger, _target.Name, reason, delay.TotalSeconds);
                try
                {
                    await Task.Delay(delay, _time, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
        finally
        {
            _grabber.Unregister(_target.CameraId);
            await EndOpenEventAsync().ConfigureAwait(false);
        }
    }

    private async Task<string> RunOnceAsync(CancellationToken stopToken)
    {
        // Ein Dekoder, der von selbst endet (Absturz, abgeschossen), bricht den Lauf auch ohne laufenden Schreibvorgang ab.
        using var run = CancellationTokenSource.CreateLinkedTokenSource(stopToken);
        var cancellationToken = run.Token;
        var fetcher = new HlsSegmentFetcher(_proxy, _time);
        MotionDecoderProcess? decoder = null;
        Uri? decoderInit = null;
        Task reader = Task.CompletedTask;
        string? lastError = null;
        _decoderCrashed = false;
        try
        {
            await foreach (var result in fetcher.ReadAsync(_target.StreamUrl, _lastSequence, cancellationToken).ConfigureAwait(false))
            {
                if (result.Segment is not { } segment)
                {
                    lastError = result.Error;
                    LogSegmentError(_logger, _target.Name, result.Error ?? "?");
                    continue;
                }

                var arrived = _time.GetUtcNow();
                LogSegment(_logger, _target.Name, segment.Sequence, segment.Bytes.Length);
                // Neues Init-Segment oder Wechsel zwischen MPEG-TS und fMP4 braucht ebenfalls einen neuen Dekoder.
                var restart = segment.Discontinuity || segment.InitUri != decoderInit;
                if (decoder is not null && (restart || decoder.Exited.IsCompleted))
                {
                    if (!restart)
                    {
                        return "Dekoder beendet";
                    }

                    LogDiscontinuity(_logger, _target.Name, segment.Sequence);
                    await StopDecoderAsync(decoder, reader).ConfigureAwait(false);
                    decoder = null;
                }

                if (decoder is null)
                {
                    _timeline.Reset();
                    _clips.Reset();
                    _detector.Reset();
                    _stoppingDecoder = false;
                    decoder = MotionDecoderProcess.Start(
                        _ffmpegPath, _job, _decoderLogger, _time, _target.Name, segment.IsFragmentedMp4);
                    decoderInit = segment.InitUri;
                    var current = decoder;
                    reader = Task.Run(() => ReadFramesAsync(current, run), CancellationToken.None);
                    if (segment.IsFragmentedMp4 && !await decoder.WriteAsync(segment.Init, cancellationToken).ConfigureAwait(false))
                    {
                        break;
                    }
                }

                _timeline.Add(segment, arrived);
                if (_clips.Add(segment) is { } capped && _clipJob is { } job)
                {
                    // Die Bewegung läuft weiter, der Clip endet an der Höchstdauer.
                    StartRemux(job, capped);
                }

                if (!await decoder.WriteAsync(segment.Bytes, cancellationToken).ConfigureAwait(false))
                {
                    break;
                }

                _lastSequence = segment.Sequence;
            }

            return _decoderCrashed ? "Dekoder beendet"
                : stopToken.IsCancellationRequested ? "gestoppt"
                : $"Playlist nicht verfügbar ({lastError ?? "Ende"})";
        }
        finally
        {
            if (decoder is not null)
            {
                await StopDecoderAsync(decoder, reader).ConfigureAwait(false);
            }
        }
    }

    private async Task StopDecoderAsync(MotionDecoderProcess decoder, Task reader)
    {
        _stoppingDecoder = true;
        await decoder.DisposeAsync().ConfigureAwait(false);
        try
        {
            await reader.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Abbruch während einer Bildaufnahme.
        }
        catch (Exception ex)
        {
            LogFailed(_logger, ex, _target.Name);
        }

        LogFrames(_logger, _target.Name, Interlocked.Exchange(ref _frames, 0));

        // Der Detektor beginnt mit dem nächsten Dekoder neu; eine laufende Bewegung endet hier.
        await EndOpenEventAsync().ConfigureAwait(false);
    }

    private async Task ReadFramesAsync(MotionDecoderProcess decoder, CancellationTokenSource run)
    {
        try
        {
            await AnalyzeFramesAsync(decoder, run.Token).ConfigureAwait(false);
        }
        finally
        {
            if (!_stoppingDecoder && !run.IsCancellationRequested)
            {
                _decoderCrashed = true;
                LogDecoderLost(_logger, _target.Name, decoder.ProcessId);
                await run.CancelAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task AnalyzeFramesAsync(MotionDecoderProcess decoder, CancellationToken cancellationToken)
    {
        long index = 0;
        (TimeSpan Time, MotionBox Box)? previous = null;
        await foreach (var frame in decoder.ReadFramesAsync(cancellationToken).ConfigureAwait(false))
        {
            var streamTime = index++ * MotionFfmpegArguments.FrameInterval;
            Interlocked.Increment(ref _frames);
            var result = _detector.Process(frame.Span, streamTime);
            _clips.Observe(streamTime);
            if (result.Active)
            {
                _tracker.Observe(result.Fraction);
            }

            if (result.Transition == MotionTransition.MotionStarted)
            {
                await OnStartedAsync(streamTime, result, cancellationToken).ConfigureAwait(false);
            }
            else if (result.Transition == MotionTransition.MotionEnded)
            {
                await EndOpenEventAsync(streamTime).ConfigureAwait(false);
            }

            if (_clipJob is { } job)
            {
                // Das Bild vor dem Beginn zählte schon zur Bewegung (MotionDetector.FramesToStart): Der Rahmen erscheint mit ihr.
                if (result.Transition == MotionTransition.MotionStarted && previous is { } before
                    && _clips.ClipTime(before.Time) is { } beforeTime)
                {
                    job.Track.Add(beforeTime, before.Box);
                }

                if (result.Active && result.Box is { } box && _clips.ClipTime(streamTime) is { } clipTime)
                {
                    job.Track.Add(clipTime, box);
                }
            }

            previous = result.Box is { } current ? (streamTime, current) : null;
        }
    }

    private async Task OnStartedAsync(TimeSpan streamTime, MotionFrameResult result, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        var position = _timeline.Locate(streamTime);
        var start = position is null || position.EstimatedUtc > now ? now : position.EstimatedUtc;
        var name = _nameOf(_target.CameraId) ?? _target.Name;
        var started = _tracker.Start(name, start, result.Fraction);
        var clipStart = _clips.Start(streamTime);
        var (clipFile, trackFile) = _tracker.ClipFilesOf(started);
        _clipJob = clipStart is null ? null : new MotionClipJob(started.Id, clipFile, trackFile);
        if (clipStart is { } clipBegin)
        {
            LogClipStarted(_logger, name, (streamTime - clipBegin).TotalSeconds);
        }

        var grabbed = position is not null && await _grabber.GrabAsync(
            _ffmpegPath,
            position.Segment,
            position.Offset,
            _store.GetFullPath(started.ImageFile!),
            _store.GetFullPath(started.ThumbFile!),
            cancellationToken).ConfigureAwait(false);
        if (!grabbed)
        {
            _tracker.DropImages();
        }

        var motionEvent = _tracker.Current!;
        try
        {
            await _store.AppendStartAsync(motionEvent, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogStoreFailed(_logger, ex, _target.Name);
        }

        var latency = position is null ? -1 : (_time.GetUtcNow() - position.ArrivedUtc).TotalMilliseconds;
        LogMotionStarted(
            _logger, name, motionEvent.Id, position?.Segment.Sequence ?? -1, position?.Offset.TotalSeconds ?? 0,
            result.Fraction, result.Box, latency, motionEvent.ImageFile ?? "–");
        Raise(new MotionChangedEventArgs(_target.CameraId, true, result.Fraction, result.Box));
        _stored(motionEvent);
    }

    /// <summary>Schließt ein offenes Ereignis und beendet dessen Clip.</summary>
    /// <param name="streamTime">Dekoder-Zeit des letzten Bilds der Bewegung; <c>null</c> = alle gehaltenen Segmente (Dekoder-Stopp).</param>
    private async Task EndOpenEventAsync(TimeSpan? streamTime = null)
    {
        var job = _clipJob;
        if (_clips.Stop(streamTime) is { } clip && job is not null)
        {
            StartRemux(job, clip);
        }

        var ended = _tracker.End(_time.GetUtcNow());
        if (ended is null)
        {
            return;
        }

        _clipJob = null;
        if (job is not null && job.EventId == ended.Id)
        {
            ended = job.EventEnded(ended);
        }

        try
        {
            await _store.AppendEndAsync(ended).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogStoreFailed(_logger, ex, _target.Name);
        }

        LogMotionEnded(_logger, ended.CameraName, ended.Id, (ended.EndUtc!.Value - ended.StartUtc).TotalSeconds, ended.Peak);
        Raise(new MotionChangedEventArgs(_target.CameraId, false, 0, null));
        _stored(ended);
    }

    private void StartRemux(MotionClipJob job, ClipSegments clip)
    {
        var camera = _target.Name;
        var task = Task.Run(() => RemuxAsync(job, clip, camera));
        lock (_remuxLock)
        {
            _remuxes.RemoveAll(t => t.IsCompleted);
            _remuxes.Add(task);
        }
    }

    private async Task RemuxAsync(MotionClipJob job, ClipSegments clip, string camera)
    {
        try
        {
            var written = await _clipWriter.WriteAsync(clip, _store.GetFullPath(job.ClipFile), camera).ConfigureAwait(false);
            var hasTrack = false;
            if (written)
            {
                try
                {
                    await File.WriteAllTextAsync(_store.GetFullPath(job.TrackFile), job.Track.Serialize(clip.Duration)).ConfigureAwait(false);
                    hasTrack = true;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    LogStoreFailed(_logger, ex, camera);
                }
            }

            var update = job.ClipFinished(written ? (long)Math.Round(clip.Duration.TotalMilliseconds) : null, hasTrack);
            if (update is not null)
            {
                await _store.AppendUpdateAsync(update).ConfigureAwait(false);
                _stored(update);
            }
        }
        catch (Exception ex)
        {
            // Ein fehlgeschlagener Clip lässt das Ereignis mit Standbild bestehen.
            LogFailed(_logger, ex, camera);
        }
    }

    private void Raise(MotionChangedEventArgs args)
    {
        try
        {
            _changed(args);
        }
        catch (Exception ex)
        {
            LogFailed(_logger, ex, _target.Name);
        }
    }

    // Kein [LoggerMessage]: Der Generator läuft im WPF-Hilfsprojekt (*_wpftmp.csproj) ab SDK 10.0.4xx doppelt (CS0757/CS0102).
    private static void LogReconfigured(ILogger logger, string camera, double threshold, double area, int zones) =>
        logger.LogInformation("Bewegung {Camera}: Erkennung neu eingestellt ohne Neustart (Δ ≥ {Threshold:0.#}, Fläche ≥ {Area:P1}, {Zones} Zonen)", camera, threshold, area, zones);

    private static void LogClipStarted(ILogger logger, string camera, double preRoll) =>
        logger.LogInformation("Bewegung {Camera}: Clip beginnt {PreRoll:0.0} s vor dem Ereignis", camera, preRoll);

    private static void LogStarting(ILogger logger, string camera, double threshold, double area, int zones) =>
        logger.LogInformation("Bewegung {Camera}: Pipeline startet (Δ ≥ {Threshold:0.#}, Fläche ≥ {Area:P1}, {Zones} Zonen)", camera, threshold, area, zones);

    private static void LogStopped(ILogger logger, string camera, long milliseconds) =>
        logger.LogInformation("Bewegung {Camera}: Pipeline gestoppt nach {Milliseconds} ms", camera, milliseconds);

    private static void LogSegment(ILogger logger, string camera, long sequence, int bytes) =>
        logger.LogDebug("Bewegung {Camera}: Segment {Sequence} eingetroffen ({Bytes} B)", camera, sequence, bytes);

    private static void LogSegmentError(ILogger logger, string camera, string error) =>
        logger.LogDebug("Bewegung {Camera}: Abruf fehlgeschlagen ({Error})", camera, error);

    private static void LogDiscontinuity(ILogger logger, string camera, long sequence) =>
        logger.LogInformation("Bewegung {Camera}: Diskontinuität vor Segment {Sequence}, Dekoder startet neu", camera, sequence);

    private static void LogFrames(ILogger logger, string camera, long frames) =>
        logger.LogInformation("Bewegung {Camera}: {Frames} Frames analysiert", camera, frames);

    private static void LogDecoderLost(ILogger logger, string camera, int processId) =>
        logger.LogWarning("Bewegung {Camera}: Dekoder (PID {ProcessId}) unerwartet beendet", camera, processId);

    private static void LogInterrupted(ILogger logger, string camera, string reason, double seconds) =>
        logger.LogWarning("Bewegung {Camera}: Pipeline unterbrochen ({Reason}), Neustart in {Seconds} s", camera, reason, seconds);

    private static void LogFailed(ILogger logger, Exception exception, string camera) =>
        logger.LogError(exception, "Bewegung {Camera}: Fehler in der Pipeline", camera);

    private static void LogStoreFailed(ILogger logger, Exception exception, string camera) =>
        logger.LogError(exception, "Bewegung {Camera}: Ereignis konnte nicht gespeichert werden", camera);

    private static void LogMotionStarted(
        ILogger logger, string camera, Guid id, long sequence, double offset, double fraction, MotionBox? box, double latency,
        string image) =>
        logger.LogInformation(
            "Bewegung {Camera}: Beginn {EventId} (Segment {Sequence} +{Offset:0.0} s, Fläche {Fraction:P1}, Region {Box}, {Latency:0} ms seit Segment-Eintreffen, Bild {Image})",
            camera, id.ToString(), sequence, offset, fraction, Describe(box), latency, image);

    private static string Describe(MotionBox? box) => box is { } b
        ? string.Create(CultureInfo.InvariantCulture, $"x {b.X:P0} y {b.Y:P0} b {b.Width:P0} h {b.Height:P0}")
        : "–";

    private static void LogMotionEnded(ILogger logger, string camera, Guid id, double seconds, double peak) =>
        logger.LogInformation("Bewegung {Camera}: Ende {EventId} nach {Seconds:0.0} s (Spitze {Peak:P1})", camera, id.ToString(), seconds, peak);
}
