namespace CctvTray.Core.Motion;

/// <summary>Ein Ergebnis des <see cref="HlsSegmentFetcher"/>: entweder ein Segment oder ein Fehler.</summary>
/// <param name="Segment">Das geladene Segment oder <see langword="null"/> bei einem Fehler.</param>
/// <param name="Error">Kurzer Fehlergrund (z. B. <c>status 404</c>, <c>playlist</c>) oder <see langword="null"/>.</param>
/// <param name="Uri">Betroffene Original-Adresse.</param>
public sealed record HlsFetchResult(HlsSegment? Segment, string? Error, Uri Uri);
