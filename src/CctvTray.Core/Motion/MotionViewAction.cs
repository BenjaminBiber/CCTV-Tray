namespace CctvTray.Core.Motion;

/// <summary>Was die Ansicht nach einer Entscheidung der <see cref="MotionViewPolicy"/> tun soll.</summary>
public enum MotionViewAction
{
    /// <summary>Geschlossenen Monitor ohne Fokuswechsel in der Einzelansicht der Kamera öffnen.</summary>
    ShowFlyoutNoActivate,

    /// <summary>Offenen Monitor auf die Einzelansicht der Kamera umschalten.</summary>
    SwitchToSingle,

    /// <summary>Zur Ansicht vor dem automatischen Umschalten zurückkehren.</summary>
    RestorePrevious,

    /// <summary>Automatisch geöffneten Monitor wieder schließen.</summary>
    HideFlyout,
}
