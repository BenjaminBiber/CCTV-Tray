using CctvTray.App.Platform;

namespace CctvTray.App.Motion;

/// <summary>
/// Vollbild- und „Nicht stören“-Sperre für das automatische Öffnen (specs/003 US2.3) über
/// <c>SHQueryUserNotificationState</c>.
/// </summary>
public sealed class FullscreenGuard
{
    private const int QunsBusy = 2;
    private const int QunsRunningD3DFullScreen = 3;
    private const int QunsPresentationMode = 4;
    private const int QunsQuietTime = 6;

    /// <summary>Erzwingt „besetzt“ (Debug-Argument <c>--dev-motion-busy</c>).</summary>
    public bool SimulateBusy { get; set; }

    /// <summary>Liefert <c>true</c>, wenn Vollbild, Präsentation oder „Nicht stören“ aktiv sind.</summary>
    /// <returns><c>true</c> bei gesperrtem Öffnen; bei Fehlern <c>false</c>.</returns>
    public bool IsBusy()
    {
        if (SimulateBusy)
        {
            return true;
        }

        if (NativeMethods.SHQueryUserNotificationState(out var state) != 0)
        {
            return false;
        }

        return state is QunsBusy or QunsRunningD3DFullScreen or QunsPresentationMode or QunsQuietTime;
    }
}
