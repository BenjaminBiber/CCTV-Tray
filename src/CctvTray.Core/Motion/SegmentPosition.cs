namespace CctvTray.Core.Motion;

/// <summary>Stelle eines Analyse-Frames in einem gehaltenen Segment (<see cref="SegmentTimeline.Locate"/>).</summary>
/// <param name="Segment">Segment, in dem der Frame liegt (mit Bytes für das Ereignisbild).</param>
/// <param name="Offset">Abstand vom Beginn des Segments.</param>
/// <param name="ArrivedUtc">Zeitpunkt, an dem das Segment geladen war.</param>
/// <param name="EstimatedUtc">
/// Geschätzte Echtzeit des Frames: Eintreffen des Segments minus der Rest des Segments nach dem Frame
/// (ein Live-Segment trifft ein, sobald es fertig aufgenommen ist).
/// </param>
public sealed record SegmentPosition(HlsSegment Segment, TimeSpan Offset, DateTimeOffset ArrivedUtc, DateTimeOffset EstimatedUtc);
