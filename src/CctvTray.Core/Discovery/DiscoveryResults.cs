using CctvTray.Core.Settings;

namespace CctvTray.Core.Discovery;

/// <summary>
/// Baut aus den klassifizierten Streams die Ergebnisliste des Erkennungsdialogs und macht aus der Auswahl
/// neue Kameras ohne Duplikate (US3 Szenarien 2–3, FR-033).
/// </summary>
public static class DiscoveryResults
{
    /// <summary>
    /// Ergebnisliste mit Namensvorschlägen; schon eingerichtete Streams sind markiert und abgewählt.
    /// </summary>
    /// <param name="streams">Streams nach <see cref="PlaylistClassifier.Classify"/>.</param>
    /// <param name="pageTitle">Titel der Seite für generische Namen.</param>
    /// <param name="existing">Vorhandene Kameras.</param>
    /// <returns>Je Stream ein Ergebnis in derselben Reihenfolge.</returns>
    public static IReadOnlyList<DiscoveryResult> Build(
        IReadOnlyList<ClassifiedStream> streams, string? pageTitle, IEnumerable<Camera> existing)
    {
        ArgumentNullException.ThrowIfNull(streams);
        ArgumentNullException.ThrowIfNull(existing);
        var configured = NormalizedUrls(existing);
        var names = NameSuggester.SuggestAll(streams.Select(stream => stream.StreamUrl).ToList(), pageTitle);
        return streams
            .Select((stream, i) => new DiscoveryResult(
                stream.StreamUrl.AbsoluteUri,
                names[i],
                stream.IsMaster,
                configured.Contains(UrlNormalizer.Normalize(stream.StreamUrl))))
            .ToList();
    }

    /// <summary>
    /// Neue Kameras aus der Auswahl; Streams, die schon eingerichtet oder bereits weiter oben ausgewählt sind,
    /// sowie ungültige Adressen werden übersprungen.
    /// </summary>
    /// <param name="picks">Ausgewählte Streams mit Namen.</param>
    /// <param name="sourcePage">Seite, aus der die Streams erkannt wurden.</param>
    /// <param name="existing">Vorhandene Kameras.</param>
    /// <returns>Die anzulegenden Kameras.</returns>
    public static IReadOnlyList<Camera> ToCameras(IEnumerable<DiscoveryPick> picks, Uri sourcePage, IEnumerable<Camera> existing)
    {
        ArgumentNullException.ThrowIfNull(picks);
        ArgumentNullException.ThrowIfNull(sourcePage);
        ArgumentNullException.ThrowIfNull(existing);
        var taken = NormalizedUrls(existing);
        var cameras = new List<Camera>();
        foreach (var pick in picks)
        {
            if (!CameraList.TryParseStreamUrl(pick.StreamUrl, out var uri) || !taken.Add(UrlNormalizer.Normalize(uri)))
            {
                continue;
            }

            cameras.Add(new Camera
            {
                Id = Guid.NewGuid(),
                Name = pick.Name.Trim(),
                StreamUrl = uri.AbsoluteUri,
                Enabled = true,
                SourcePageUrl = sourcePage.AbsoluteUri,
            });
        }

        return cameras;
    }

    private static HashSet<string> NormalizedUrls(IEnumerable<Camera> cameras) =>
        cameras
            .Select(camera => CameraList.TryParseStreamUrl(camera.StreamUrl, out var uri) ? UrlNormalizer.Normalize(uri) : null)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
}
