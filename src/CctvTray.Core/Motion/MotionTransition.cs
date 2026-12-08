namespace CctvTray.Core.Motion;

/// <summary>Zustandswechsel, den ein Frame ausgelöst hat.</summary>
public enum MotionTransition
{
    /// <summary>Kein Wechsel.</summary>
    None,

    /// <summary>Bewegung hat begonnen (2. Frame in Folge über der Schwelle).</summary>
    MotionStarted,

    /// <summary>Bewegung ist beendet (5 s ohne Frame über der Schwelle oder Reset).</summary>
    MotionEnded,
}
