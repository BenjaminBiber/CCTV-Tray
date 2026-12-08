namespace CctvTray.Core.Motion;

/// <summary>Ergebnis von <see cref="HlsPlaylistParser.Parse"/>: Master- oder Media-Playlist.</summary>
public sealed class HlsPlaylist
{
    /// <summary>Erzeugt eine Playlist.</summary>
    /// <param name="variants">Varianten (nur Master-Playlist).</param>
    /// <param name="segments">Segmente (nur Media-Playlist).</param>
    /// <param name="targetDuration">Wert von <c>#EXT-X-TARGETDURATION</c>.</param>
    /// <param name="mediaSequence">Wert von <c>#EXT-X-MEDIA-SEQUENCE</c> (Standard 0).</param>
    /// <param name="endList">Die Playlist enthält <c>#EXT-X-ENDLIST</c>.</param>
    public HlsPlaylist(
        IReadOnlyList<HlsVariant> variants,
        IReadOnlyList<HlsMediaSegment> segments,
        TimeSpan targetDuration,
        long mediaSequence,
        bool endList)
    {
        Variants = variants;
        Segments = segments;
        TargetDuration = targetDuration;
        MediaSequence = mediaSequence;
        EndList = endList;
    }

    /// <summary>Varianten einer Master-Playlist; leer bei einer Media-Playlist.</summary>
    public IReadOnlyList<HlsVariant> Variants { get; }

    /// <summary>Segmente einer Media-Playlist in Reihenfolge.</summary>
    public IReadOnlyList<HlsMediaSegment> Segments { get; }

    /// <summary>Wert von <c>#EXT-X-TARGETDURATION</c>; <see cref="TimeSpan.Zero"/>, wenn er fehlt.</summary>
    public TimeSpan TargetDuration { get; }

    /// <summary>Sequenznummer des ersten Segments.</summary>
    public long MediaSequence { get; }

    /// <summary>Die Playlist ist abgeschlossen (<c>#EXT-X-ENDLIST</c>).</summary>
    public bool EndList { get; }

    /// <summary>Es ist eine Master-Playlist (mindestens eine Variante).</summary>
    public bool IsMaster => Variants.Count > 0;

    /// <summary>Die Variante mit der kleinsten <c>BANDWIDTH</c> oder <see langword="null"/> bei einer Media-Playlist.</summary>
    public HlsVariant? SmallestVariant => Variants.Count == 0 ? null : Variants.MinBy(v => v.Bandwidth);
}
