namespace CctvTray.Core.Playback;

/// <summary>Zustand des globalen Stream-Lebenszyklus (data-model.md › 6.2).</summary>
public enum StreamLifecycleState
{
    /// <summary>Keine Streams aktiv.</summary>
    Stopped,

    /// <summary>Flyout offen, Streams laufen.</summary>
    Running,

    /// <summary>Flyout geschlossen, Streams laufen im Nachlauf weiter.</summary>
    Grace,
}
