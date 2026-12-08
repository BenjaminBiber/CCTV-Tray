namespace CctvTray.Core.Motion;

/// <summary>Ein Segment-Eintrag einer HLS-Media-Playlist (noch ohne Inhalt).</summary>
/// <param name="Sequence">Media-Sequence-Nummer des Segments.</param>
/// <param name="Duration">Dauer aus <c>#EXTINF</c>.</param>
/// <param name="Uri">Absolute Adresse des Segments (inklusive Query-String).</param>
/// <param name="Discontinuity">Vor dem Segment steht <c>#EXT-X-DISCONTINUITY</c>.</param>
public sealed record HlsMediaSegment(long Sequence, TimeSpan Duration, Uri Uri, bool Discontinuity)
{
    /// <summary>
    /// Init-Segment aus dem davorstehenden <c>#EXT-X-MAP</c> (fragmentiertes MP4); <c>null</c> bei MPEG-TS.
    /// </summary>
    public Uri? InitUri { get; init; }
}
