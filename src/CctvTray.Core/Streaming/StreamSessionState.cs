namespace CctvTray.Core.Streaming;

/// <summary>Zustand einer Sendesitzung; erlaubte Wechsel in <see cref="StreamSessionTransitions"/>.</summary>
public enum StreamSessionState
{
    /// <summary>Kein ffmpeg, kein Server, kein Arbeitsordner.</summary>
    Stopped,

    /// <summary>ffmpeg und Server laufen, das erste Segment fehlt noch.</summary>
    Starting,

    /// <summary>Playlist mit mindestens einem Segment ist abrufbar.</summary>
    Live,

    /// <summary>Stopp läuft: ffmpeg, Server und Arbeitsordner werden freigegeben.</summary>
    Stopping,

    /// <summary>Start oder Sendung ist gescheitert; wird aufgeräumt und geht danach in <see cref="Stopped"/> über.</summary>
    Failed,
}
