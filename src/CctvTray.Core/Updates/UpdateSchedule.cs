namespace CctvTray.Core.Updates;

/// <summary>Regel für die automatische Update-Prüfung beim Start (research.md › R12).</summary>
public static class UpdateSchedule
{
    /// <summary>Mindestabstand zwischen zwei automatischen Prüfungen.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    /// <summary>
    /// Ermittelt, ob beim Start automatisch geprüft werden soll.
    /// </summary>
    /// <param name="lastCheckUtc">Zeitpunkt der letzten Prüfung; <c>null</c> = nie.</param>
    /// <param name="now">Aktueller Zeitpunkt.</param>
    /// <returns><see langword="true"/>, wenn die letzte Prüfung fehlt, älter als 24 h ist oder in der Zukunft liegt.</returns>
    public static bool IsDue(DateTimeOffset? lastCheckUtc, DateTimeOffset now) =>
        lastCheckUtc is not { } last || last > now || now - last >= Interval;
}
