namespace CctvTray.Core.Motion;

/// <summary>
/// Fertig geplanter Clip eines Bewegungsereignisses: zusammenhängende Segmente ohne Diskontinuität, die ohne
/// Neukodierung zu einer MP4 zusammengesetzt werden (<see cref="ClipPlanner"/>).
/// </summary>
/// <param name="Segments">Segmente in Reihenfolge (mindestens eins); bei fMP4 tragen alle dasselbe Init-Segment.</param>
/// <param name="StreamStart">Dekoder-Zeit des Clipbeginns (Beginn des ersten Segments).</param>
/// <param name="Capped"><c>true</c>, wenn der Clip an der Höchstdauer endet, obwohl die Bewegung weiterlief.</param>
public sealed record ClipSegments(IReadOnlyList<HlsSegment> Segments, TimeSpan StreamStart, bool Capped)
{
    /// <summary>Dauer des Clips (Summe der Segmentdauern).</summary>
    public TimeSpan Duration => Segments.Aggregate(TimeSpan.Zero, (sum, s) => sum + s.Duration);

    /// <summary><c>true</c> bei fragmentiertem MP4: Das Init-Segment des ersten Segments steht vor den Fragmenten.</summary>
    public bool IsFragmentedMp4 => Segments[0].IsFragmentedMp4;

    /// <summary>Init-Segment (leer bei MPEG-TS).</summary>
    public ReadOnlyMemory<byte> Init => Segments[0].Init;

    /// <summary>Summe der Segmentbytes ohne Init-Segment.</summary>
    public long Bytes => Segments.Sum(s => (long)s.Bytes.Length);
}
