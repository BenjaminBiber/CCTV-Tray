namespace CctvTray.Core.Motion;

/// <summary>Zustand der <see cref="MotionViewPolicy"/>.</summary>
public enum MotionViewMode
{
    /// <summary>Keine automatische Ansicht aktiv.</summary>
    Idle,

    /// <summary>Monitor wurde wegen Bewegung automatisch geöffnet.</summary>
    AutoShown,

    /// <summary>Offener Monitor wurde wegen Bewegung automatisch umgeschaltet.</summary>
    AutoSwitched,
}
