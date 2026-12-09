namespace CctvTray.Core.Motion;

/// <summary>Inhalt einer Spur-Datei <c>….track.json</c>.</summary>
/// <param name="Version">Formatversion (<see cref="MotionTrack.CurrentVersion"/>).</param>
/// <param name="Points">Punkte je Analysebild, nach Zeit aufsteigend.</param>
public sealed record MotionTrackFile(int Version, IReadOnlyList<MotionTrackPoint> Points);
