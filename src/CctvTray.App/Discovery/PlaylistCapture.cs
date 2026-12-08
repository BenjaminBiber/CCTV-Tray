using System.Diagnostics;
using System.Net.Http;
using CctvTray.Core.Discovery;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Discovery;

/// <summary>
/// Gesammelte Playlist-Adressen eines Erkennungslaufs. Jede normalisierte Adresse wird genau einmal geladen,
/// zuerst ohne Sitzungsparameter (research.md › R8: „beim Speichern abgeschnitten, sofern die URL ohne sie gültig ist“).
/// Nur im UI-Thread benutzen.
/// </summary>
internal sealed class PlaylistCapture
{
    private readonly HttpClient _http;
    private readonly ILogger _logger;
    private readonly CancellationToken _cancellationToken;
    private readonly HashSet<string> _keys = new(StringComparer.Ordinal);
    private readonly List<Task<CapturedPlaylist?>> _loads = [];
    private readonly Stopwatch _sinceLastNew = Stopwatch.StartNew();

    /// <summary>
    /// Erzeugt die Sammlung.
    /// </summary>
    /// <param name="http">Client mit eigenen Cookies für diesen Lauf.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="cancellationToken">Bricht laufende Ladevorgänge ab.</param>
    public PlaylistCapture(HttpClient http, ILogger logger, CancellationToken cancellationToken)
    {
        _http = http;
        _logger = logger;
        _cancellationToken = cancellationToken;
    }

    /// <summary>Zahl der verschiedenen mitgeschnittenen Adressen.</summary>
    public int Count => _loads.Count;

    /// <summary>Zeit seit der letzten neuen Adresse.</summary>
    public TimeSpan SinceLastNew => _sinceLastNew.Elapsed;

    /// <summary>Nimmt eine mitgeschnittene Adresse auf und startet ihren Ladevorgang, wenn sie neu ist.</summary>
    /// <param name="url">Adresse der Anfrage.</param>
    public void Add(Uri url)
    {
        var key = UrlNormalizer.Normalize(url);
        if (!_keys.Add(key))
        {
            return;
        }

        _logger.LogInformation("Erkennung: Playlist-Anfrage {Url}", url);
        _loads.Add(LoadAsync(url, new Uri(key)));
        _sinceLastNew.Restart();
    }

    /// <summary>Wartet auf alle Ladevorgänge.</summary>
    /// <returns>Die erfolgreich geladenen Playlists in Reihenfolge des Mitschnitts.</returns>
    public async Task<IReadOnlyList<CapturedPlaylist>> LoadedAsync()
    {
        var loaded = await Task.WhenAll(_loads);
        return loaded.OfType<CapturedPlaylist>().ToList();
    }

    private async Task<CapturedPlaylist?> LoadAsync(Uri url, Uri normalized)
    {
        if (normalized != url && await TryLoadAsync(normalized) is { } clean)
        {
            return clean;
        }

        return await TryLoadAsync(url);
    }

    private async Task<CapturedPlaylist?> TryLoadAsync(Uri url)
    {
        try
        {
            using var response = await _http.GetAsync(url, _cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Erkennung: {Url} antwortet {Status}", url, (int)response.StatusCode);
                return null;
            }

            var content = await response.Content.ReadAsStringAsync(_cancellationToken);
            return PlaylistClassifier.IsPlaylist(content) ? new CapturedPlaylist(url, content) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or InvalidOperationException or ObjectDisposedException)
        {
            _logger.LogInformation("Erkennung: {Url} nicht ladbar ({Message})", url, ex.Message);
            return null;
        }
    }
}
