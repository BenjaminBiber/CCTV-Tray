using System.Runtime.CompilerServices;
using System.Text;
using CctvTray.Core.Playback;

namespace CctvTray.Core.Motion;

/// <summary>
/// Lädt die Segmente einer HLS-Kamera im Host über den <see cref="StreamProxy"/> (gleiche Cookies,
/// Whitelist und Redirects wie die Wiedergabe), wählt bei einer Master-Playlist die kleinste
/// <c>BANDWIDTH</c> und fragt die Media-Playlist im Takt <c>TARGETDURATION/2</c> ab
/// (specs/003-bewegungserkennung/plan.md › Segment-Fetcher). Jedes Segment wird genau einmal
/// geliefert und im <see cref="SegmentCache"/> des Proxys abgelegt. Fehler sind Ergebnisse, keine Ausnahmen.
/// </summary>
public sealed class HlsSegmentFetcher
{
    /// <summary>Anzahl der vorgehaltenen letzten Segmente (für das Ereignisbild).</summary>
    public const int RecentCount = 3;

    private const int MaxExactBuffer = 64 * 1024 * 1024;

    private static readonly TimeSpan FallbackInterval = TimeSpan.FromSeconds(1);
    private static readonly Dictionary<string, string> RequestHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        [StreamProxy.BypassCacheHeader] = "1",
    };

    private readonly StreamProxy _proxy;
    private readonly TimeProvider _time;
    private readonly Queue<HlsSegment> _recent = new();
    private readonly Lock _lock = new();

    /// <summary>Erzeugt den Fetcher.</summary>
    /// <param name="proxy">Proxy der Wiedergabe; sein <see cref="StreamProxy.SegmentCache"/> wird gefüllt.</param>
    /// <param name="time">Zeitquelle für den Abfragetakt.</param>
    public HlsSegmentFetcher(StreamProxy proxy, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(proxy);
        ArgumentNullException.ThrowIfNull(time);
        _proxy = proxy;
        _time = time;
    }

    /// <summary>Die zuletzt geladenen Segmente (höchstens <see cref="RecentCount"/>, älteste zuerst).</summary>
    public IReadOnlyList<HlsSegment> Recent
    {
        get
        {
            lock (_lock)
            {
                return [.. _recent];
            }
        }
    }

    /// <summary>
    /// Liefert die Segmente der Kamera, bis der Token abbricht, die Playlist endet oder sie nicht
    /// mehr geladen werden kann (dann ist das letzte Ergebnis ein Fehler). Abbruch beendet die
    /// Aufzählung ohne Ausnahme.
    /// </summary>
    /// <param name="playlistUri">Original-Adresse der Master- oder Media-Playlist.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Segmente in Reihenfolge und Fehler einzelner Segmente.</returns>
    public IAsyncEnumerable<HlsFetchResult> ReadAsync(Uri playlistUri, CancellationToken cancellationToken = default) =>
        ReadAsync(playlistUri, null, cancellationToken);

    /// <summary>
    /// Wie <see cref="ReadAsync(Uri, CancellationToken)"/>, setzt aber nach einem früheren Lauf fort: Segmente bis
    /// einschließlich <paramref name="resumeAfter"/> werden übersprungen, damit ein Neustart der Pipeline das
    /// Playlist-Fenster nicht erneut liefert. Beginnt die Playlist neu (kleinere Sequenz), wird von vorn geliefert.
    /// </summary>
    /// <param name="playlistUri">Original-Adresse der Master- oder Media-Playlist.</param>
    /// <param name="resumeAfter">Zuletzt verarbeitete Sequenznummer oder <c>null</c>.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Segmente in Reihenfolge und Fehler einzelner Segmente.</returns>
    public async IAsyncEnumerable<HlsFetchResult> ReadAsync(
        Uri playlistUri,
        long? resumeAfter,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(playlistUri);
        var mediaUri = playlistUri;
        var last = resumeAfter;
        var gap = false;
        var resolvedVariant = false;
        Uri? initLoaded = null;
        var init = ReadOnlyMemory<byte>.Empty;

        while (!cancellationToken.IsCancellationRequested)
        {
            var (text, _, error) = await LoadAsync(mediaUri, cancellationToken).ConfigureAwait(false);
            if (cancellationToken.IsCancellationRequested)
            {
                yield break;
            }

            var playlist = text is null ? null : HlsPlaylistParser.Parse(Encoding.UTF8.GetString(text.Value.Span), mediaUri);
            if (playlist is null)
            {
                yield return new HlsFetchResult(null, error ?? "playlist", mediaUri);
                yield break;
            }

            if (playlist.SmallestVariant is { } variant)
            {
                if (resolvedVariant)
                {
                    yield return new HlsFetchResult(null, "playlist", mediaUri);
                    yield break;
                }

                mediaUri = variant.Uri;
                resolvedVariant = true;
                continue;
            }

            if (last is { } previous && playlist.Segments.Count > 0 && playlist.Segments[^1].Sequence < previous)
            {
                // Playlist neu begonnen (kleinere Sequenz): von vorn liefern.
                last = null;
                gap = true;
            }

            foreach (var entry in playlist.Segments)
            {
                if (last is { } done && entry.Sequence <= done)
                {
                    continue;
                }

                var discontinuity = gap || entry.Discontinuity || (last is { } before && entry.Sequence != before + 1);
                last = entry.Sequence;
                gap = false;

                if (entry.InitUri is { } initUri && initUri != initLoaded)
                {
                    var (initBytes, initType, initError) = await LoadAsync(initUri, cancellationToken).ConfigureAwait(false);
                    if (cancellationToken.IsCancellationRequested)
                    {
                        yield break;
                    }

                    if (initBytes is null)
                    {
                        gap = true;
                        yield return new HlsFetchResult(null, initError, initUri);
                        continue;
                    }

                    // Ein neues Init-Segment (andere Kodierung) braucht einen neuen Dekoder.
                    discontinuity |= initLoaded is not null;
                    initLoaded = initUri;
                    init = initBytes.Value;
                    _proxy.SegmentCache?.Put(initUri, init, initType);
                }

                var (bytes, contentType, segmentError) = await LoadAsync(entry.Uri, cancellationToken).ConfigureAwait(false);
                if (cancellationToken.IsCancellationRequested)
                {
                    yield break;
                }

                if (bytes is null)
                {
                    gap = true;
                    yield return new HlsFetchResult(null, segmentError, entry.Uri);
                    continue;
                }

                var segment = new HlsSegment(entry.Sequence, entry.Duration, entry.Uri, bytes.Value, discontinuity)
                {
                    InitUri = entry.InitUri,
                    Init = entry.InitUri is null ? ReadOnlyMemory<byte>.Empty : init,
                };
                _proxy.SegmentCache?.Put(entry.Uri, bytes.Value, contentType);
                Remember(segment);
                yield return new HlsFetchResult(segment, null, entry.Uri);
            }

            if (playlist.EndList)
            {
                yield break;
            }

            var interval = playlist.TargetDuration > TimeSpan.Zero ? playlist.TargetDuration / 2 : FallbackInterval;
            if (!await DelayAsync(interval, cancellationToken).ConfigureAwait(false))
            {
                yield break;
            }
        }
    }

    private void Remember(HlsSegment segment)
    {
        lock (_lock)
        {
            _recent.Enqueue(segment);
            while (_recent.Count > RecentCount)
            {
                _recent.Dequeue();
            }
        }
    }

    private async Task<bool> DelayAsync(TimeSpan interval, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(interval, _time, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private async Task<(ReadOnlyMemory<byte>? Bytes, string? ContentType, string? Error)> LoadAsync(Uri uri, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _proxy.SendAsync("GET", ProxyUrl.ToProxy(uri), RequestHeaders, cancellationToken).ConfigureAwait(false);
            if (response.Content is not { } content)
            {
                return (null, null, response.Error ?? $"status {response.StatusCode}");
            }

            await using (content.ConfigureAwait(false))
            {
                if (response.StatusCode is < 200 or >= 300)
                {
                    return (null, null, $"status {response.StatusCode}");
                }

                var contentType = response.Headers.FirstOrDefault(h => h.Key == "Content-Type").Value;
                var length = response.Headers.FirstOrDefault(h => h.Key == "Content-Length").Value;
                if (int.TryParse(length, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var size)
                    && size is > 0 and <= MaxExactBuffer)
                {
                    // Bekannte Länge: genau ein Puffer statt wachsendem MemoryStream plus Kopie (weniger Large Object Heap).
                    var exact = new byte[size];
                    var read = await content.ReadAtLeastAsync(exact, size, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
                    if (read == size)
                    {
                        return (exact, contentType, null);
                    }

                    return (null, null, "upstream");
                }

                using var buffer = new MemoryStream();
                await content.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
                return (buffer.ToArray(), contentType, null);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return (null, null, "cancelled");
        }
        catch (IOException)
        {
            return (null, null, "upstream");
        }
        catch (HttpRequestException)
        {
            return (null, null, "upstream");
        }
    }
}
