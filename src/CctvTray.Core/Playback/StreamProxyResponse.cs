namespace CctvTray.Core.Playback;

/// <summary>Antwort des <see cref="StreamProxy"/> an die WebView.</summary>
/// <param name="StatusCode">HTTP-Status.</param>
/// <param name="ReasonPhrase">Statustext.</param>
/// <param name="Headers">Response-Header in Reihenfolge (nur die erlaubten).</param>
/// <param name="Content">Body als Stream (gestreamt vom Upstream) oder <see langword="null"/> ohne Body.</param>
/// <param name="Original">Die Original-URL, falls die Proxy-Adresse gelesen werden konnte.</param>
/// <param name="Error">Kurzer Grund bei eigenen Fehlerantworten (<c>X-Cctv-Error</c>), sonst <see langword="null"/>.</param>
public sealed record StreamProxyResponse(
    int StatusCode,
    string ReasonPhrase,
    IReadOnlyList<KeyValuePair<string, string>> Headers,
    Stream? Content,
    Uri? Original,
    string? Error)
{
    /// <summary>Die Antwort stammt aus dem Segment-Cache (kein Upstream-Download).</summary>
    public bool FromCache { get; init; }

    /// <summary>
    /// Header im Format für <c>CreateWebResourceResponse</c>: <c>Name: Wert</c>, getrennt durch CRLF.
    /// </summary>
    public string HeadersText => string.Join("\r\n", Headers.Select(h => $"{h.Key}: {h.Value}"));
}
