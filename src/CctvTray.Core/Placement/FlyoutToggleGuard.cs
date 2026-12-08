namespace CctvTray.Core.Placement;

/// <summary>
/// Schutz gegen das Deaktivierungs-Race beim Tray-Klick (research.md › R5): Ein Klick aufs Tray-Icon
/// deaktiviert zuerst das Flyout, danach kommt das Klick-Event. Ein Klick innerhalb von
/// <see cref="Window"/> nach dem Ausblenden durch Deaktivierung öffnet das Flyout nicht erneut.
/// </summary>
public sealed class FlyoutToggleGuard
{
    /// <summary>Zeitfenster nach dem Ausblenden durch Deaktivierung, in dem ein Klick nicht öffnet.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromMilliseconds(250);

    private readonly TimeProvider _timeProvider;
    private long? _hiddenAt;

    /// <summary>Erzeugt den Schutz.</summary>
    /// <param name="timeProvider">Uhr.</param>
    public FlyoutToggleGuard(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <summary>Das Flyout wurde wegen Fokusverlust ausgeblendet.</summary>
    public void HiddenByDeactivation() => _hiddenAt = _timeProvider.GetTimestamp();

    /// <summary>Vergisst ein vorheriges Ausblenden durch Deaktivierung (z. B. beim Öffnen).</summary>
    public void Reset() => _hiddenAt = null;

    /// <summary>
    /// Prüft beim Tray-Klick, ob das Öffnen unterdrückt wird; eine Unterdrückung gilt nur für einen Klick.
    /// </summary>
    /// <returns><see langword="true"/>, wenn das Flyout innerhalb von <see cref="Window"/> durch Deaktivierung ausgeblendet wurde.</returns>
    public bool SuppressesOpen()
    {
        if (_hiddenAt is not { } hiddenAt) return false;
        _hiddenAt = null;
        return _timeProvider.GetElapsedTime(hiddenAt) < Window;
    }
}
