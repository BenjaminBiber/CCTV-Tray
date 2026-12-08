namespace CctvTray.Core.Streaming;

/// <summary>Daten zu <see cref="StreamSession.StateChanged"/>.</summary>
/// <param name="previous">Bisheriger Zustand.</param>
/// <param name="current">Neuer Zustand.</param>
/// <param name="reason">Anlass, z. B. „Standby“ oder die Fehlermeldung bei <see cref="StreamSessionState.Failed"/>.</param>
public sealed class StreamStateChangedEventArgs(StreamSessionState previous, StreamSessionState current, string? reason) : EventArgs
{
    /// <summary>Bisheriger Zustand.</summary>
    public StreamSessionState Previous { get; } = previous;

    /// <summary>Neuer Zustand.</summary>
    public StreamSessionState Current { get; } = current;

    /// <summary>Anlass des Wechsels; <c>null</c>, wenn es keinen besonderen gibt.</summary>
    public string? Reason { get; } = reason;
}
