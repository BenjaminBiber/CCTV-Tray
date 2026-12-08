namespace CctvTray.Core.Motion;

/// <summary>Ein geladenes HLS-Segment.</summary>
/// <param name="Sequence">Media-Sequence-Nummer.</param>
/// <param name="Duration">Dauer aus <c>#EXTINF</c>.</param>
/// <param name="Uri">Original-Adresse des Segments.</param>
/// <param name="Bytes">Inhalt (MPEG-TS bzw. ein MP4-Fragment).</param>
/// <param name="Discontinuity">Vor diesem Segment fehlt etwas oder der Stream wurde neu begonnen.</param>
public sealed record HlsSegment(long Sequence, TimeSpan Duration, Uri Uri, ReadOnlyMemory<byte> Bytes, bool Discontinuity)
{
    /// <summary>Adresse des Init-Segments (<c>#EXT-X-MAP</c>); <c>null</c> bei MPEG-TS.</summary>
    public Uri? InitUri { get; init; }

    /// <summary>Inhalt des Init-Segments; leer bei MPEG-TS. Ein Dekoder braucht ihn vor dem ersten Fragment.</summary>
    public ReadOnlyMemory<byte> Init { get; init; }

    /// <summary><c>true</c> bei fragmentiertem MP4 (mit Init-Segment), sonst MPEG-TS.</summary>
    public bool IsFragmentedMp4 => InitUri is not null;
}
