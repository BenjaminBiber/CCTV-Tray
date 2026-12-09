namespace CctvTray.Core.Motion;

/// <summary>
/// Blättern in der Vollbild-Ansicht (specs/003 FR-213): vor und zurück in der Reihenfolge und mit dem Kamerafilter der
/// Liste „Bewegungen“, an den Enden ohne Umbruch, und das Ereignis, das nach dem Löschen angezeigt wird.
/// </summary>
public static class EventNavigator
{
    /// <summary>Nächstes Ereignis der Liste (in der Liste darunter, also älter).</summary>
    /// <param name="events">Gefilterte, sortierte Liste wie im Fenster.</param>
    /// <param name="currentId">Angezeigtes Ereignis.</param>
    /// <returns>Nächstes Ereignis oder <c>null</c> am Ende bzw. wenn das aktuelle fehlt.</returns>
    public static MotionEvent? Next(IReadOnlyList<MotionEvent> events, Guid currentId) => Step(events, currentId, +1);

    /// <summary>Vorheriges Ereignis der Liste (darüber, also neuer).</summary>
    /// <param name="events">Gefilterte, sortierte Liste wie im Fenster.</param>
    /// <param name="currentId">Angezeigtes Ereignis.</param>
    /// <returns>Vorheriges Ereignis oder <c>null</c> am Anfang bzw. wenn das aktuelle fehlt.</returns>
    public static MotionEvent? Previous(IReadOnlyList<MotionEvent> events, Guid currentId) => Step(events, currentId, -1);

    /// <summary>Ereignis, das nach dem Löschen des aktuellen angezeigt wird: das nächste, sonst keins (Ansicht schließen).</summary>
    /// <param name="events">Liste vor dem Löschen.</param>
    /// <param name="deletedId">Gelöschtes Ereignis.</param>
    /// <returns>Folgendes Ereignis oder <c>null</c>.</returns>
    public static MotionEvent? AfterDelete(IReadOnlyList<MotionEvent> events, Guid deletedId) => Next(events, deletedId);

    private static MotionEvent? Step(IReadOnlyList<MotionEvent> events, Guid currentId, int direction)
    {
        ArgumentNullException.ThrowIfNull(events);
        for (var i = 0; i < events.Count; i++)
        {
            if (events[i].Id == currentId)
            {
                var target = i + direction;
                return target >= 0 && target < events.Count ? events[target] : null;
            }
        }

        return null;
    }
}
