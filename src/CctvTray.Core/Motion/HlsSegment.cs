namespace CctvTray.Core.Motion;

/// <summary>Ein geladenes HLS-Segment.</summary>
/// <param name="Sequence">Media-Sequence-Nummer.</param>
/// <param name="Duration">Dauer aus <c>#EXTINF</c>.</param>
/// <param name="Uri">Original-Adresse des Segments.</param>
/// <param name="Bytes">Inhalt (TS-Daten).</param>
/// <param name="Discontinuity">Vor diesem Segment fehlt etwas oder der Stream wurde neu begonnen.</param>
public sealed record HlsSegment(long Sequence, TimeSpan Duration, Uri Uri, ReadOnlyMemory<byte> Bytes, bool Discontinuity);
