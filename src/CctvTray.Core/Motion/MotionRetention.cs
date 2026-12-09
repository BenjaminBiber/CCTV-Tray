namespace CctvTray.Core.Motion;

/// <summary>
/// Räumt den Ereignisspeicher auf (FR-209, SC-205): erst alles älter als <c>retentionDays</c>, dann die ältesten
/// Ereignisse, bis Bilder, Clips und Spuren höchstens <c>maxStorageMb</c> belegen – jeweils samt dieser Dateien.
/// </summary>
/// <param name="store">Ereignisspeicher.</param>
/// <param name="timeProvider">Uhr.</param>
public sealed class MotionRetention(MotionEventStore store, TimeProvider timeProvider)
{
    private const long BytesPerMb = 1024 * 1024;

    /// <summary>Führt eine Aufräumrunde aus.</summary>
    /// <param name="retentionDays">Aufbewahrung in Tagen.</param>
    /// <param name="maxStorageMb">Höchstgröße in MB.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Anzahl gelöschter Ereignisse.</returns>
    public async Task<int> RunAsync(int retentionDays, int maxStorageMb, CancellationToken cancellationToken = default)
    {
        var events = await store.LoadAsync(cancellationToken).ConfigureAwait(false);
        var cutoff = timeProvider.GetUtcNow() - TimeSpan.FromDays(retentionDays);

        var remaining = new List<(MotionEvent Event, long Size)>();
        var removed = new List<MotionEvent>();
        foreach (var motionEvent in events.OrderBy(e => e.StartUtc))
        {
            if (motionEvent.StartUtc < cutoff)
            {
                removed.Add(motionEvent);
            }
            else
            {
                remaining.Add((motionEvent, store.GetFilesSize(motionEvent)));
            }
        }

        var total = remaining.Sum(r => r.Size);
        var limit = maxStorageMb * BytesPerMb;
        var skip = 0;
        while (total > limit && skip < remaining.Count)
        {
            total -= remaining[skip].Size;
            removed.Add(remaining[skip].Event);
            skip++;
        }

        if (removed.Count == 0)
        {
            return 0;
        }

        foreach (var motionEvent in removed)
        {
            store.DeleteFiles(motionEvent);
        }

        await store.RewriteAsync(remaining.Skip(skip).Select(r => r.Event), cancellationToken).ConfigureAwait(false);
        return removed.Count;
    }
}
