namespace CctvTray.Core.Motion;

/// <summary>
/// Wartezeiten zwischen Neustarts einer Analyse-Pipeline nach Fehlern (Offline-Kamera, abgestürzter Dekoder):
/// 1 s, verdoppelt bis höchstens <see cref="Maximum"/>. Nach einem stabilen Lauf beginnt sie mit <see cref="Reset"/> neu.
/// </summary>
public sealed class MotionBackoff
{
    /// <summary>Erste Wartezeit.</summary>
    public static readonly TimeSpan Initial = TimeSpan.FromSeconds(1);

    /// <summary>Längste Wartezeit.</summary>
    public static readonly TimeSpan Maximum = TimeSpan.FromSeconds(30);

    private TimeSpan _next = Initial;

    /// <summary>Liefert die nächste Wartezeit und verdoppelt die folgende.</summary>
    /// <returns>Wartezeit.</returns>
    public TimeSpan Next()
    {
        var current = _next;
        var doubled = _next * 2;
        _next = doubled > Maximum ? Maximum : doubled;
        return current;
    }

    /// <summary>Beginnt wieder bei <see cref="Initial"/>.</summary>
    public void Reset() => _next = Initial;
}
