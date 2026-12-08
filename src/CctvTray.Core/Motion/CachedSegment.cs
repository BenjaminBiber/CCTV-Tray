namespace CctvTray.Core.Motion;

/// <summary>Eintrag im <see cref="SegmentCache"/>.</summary>
/// <param name="Bytes">Inhalt des Segments.</param>
/// <param name="ContentType">Content-Type der Upstream-Antwort oder <see langword="null"/>.</param>
public sealed record CachedSegment(ReadOnlyMemory<byte> Bytes, string? ContentType);
