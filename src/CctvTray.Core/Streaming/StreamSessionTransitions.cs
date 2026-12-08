namespace CctvTray.Core.Streaming;

/// <summary>
/// Erlaubte Zustandswechsel einer Sendesitzung:
/// <c>Stopped → Starting → Live → Stopping → Stopped</c>, dazu <c>Starting|Live → Failed → Stopped</c>
/// und <c>Starting → Stopping</c> (Stopp, Standby oder App-Ende, bevor das erste Segment da ist).
/// </summary>
public static class StreamSessionTransitions
{
    /// <summary>Prüft, ob der Wechsel von <paramref name="from"/> nach <paramref name="to"/> erlaubt ist.</summary>
    /// <param name="from">Bisheriger Zustand.</param>
    /// <param name="to">Neuer Zustand.</param>
    /// <returns><see langword="true"/>, wenn der Wechsel erlaubt ist.</returns>
    public static bool IsAllowed(StreamSessionState from, StreamSessionState to) => (from, to) switch
    {
        (StreamSessionState.Stopped, StreamSessionState.Starting) => true,
        (StreamSessionState.Starting, StreamSessionState.Live) => true,
        (StreamSessionState.Starting, StreamSessionState.Failed) => true,
        (StreamSessionState.Starting, StreamSessionState.Stopping) => true,
        (StreamSessionState.Live, StreamSessionState.Stopping) => true,
        (StreamSessionState.Live, StreamSessionState.Failed) => true,
        (StreamSessionState.Stopping, StreamSessionState.Stopped) => true,
        (StreamSessionState.Failed, StreamSessionState.Stopped) => true,
        _ => false,
    };
}
