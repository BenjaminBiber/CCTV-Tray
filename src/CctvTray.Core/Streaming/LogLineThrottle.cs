namespace CctvTray.Core.Streaming;

/// <summary>
/// Kürzt Zeilen (etwa ffmpeg-stderr) und lässt je Zeitfenster nur eine Höchstzahl ins Log; unterdrückte Zeilen
/// werden bei der nächsten durchgelassenen Zeile gezählt.
/// </summary>
/// <param name="time">Zeitquelle.</param>
/// <param name="maxLines">Höchstzahl Zeilen je Fenster.</param>
/// <param name="window">Länge des Fensters.</param>
/// <param name="maxLength">Höchstlänge einer Zeile; längere enden auf „…“.</param>
public sealed class LogLineThrottle(TimeProvider time, int maxLines = 10, TimeSpan? window = null, int maxLength = 300)
{
    private readonly TimeSpan _window = window ?? TimeSpan.FromSeconds(10);
    private readonly Lock _lock = new();
    private DateTimeOffset _windowStart = DateTimeOffset.MinValue;
    private int _passed;
    private int _suppressed;

    /// <summary>Prüft eine Zeile.</summary>
    /// <param name="line">Rohzeile.</param>
    /// <returns>Der zu protokollierende Text oder <c>null</c>, wenn die Zeile leer ist oder unterdrückt wird.</returns>
    public string? Next(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return null;
        }

        var text = Shorten(line.Trim(), maxLength);
        lock (_lock)
        {
            var now = time.GetUtcNow();
            if (now - _windowStart >= _window)
            {
                _windowStart = now;
                _passed = 0;
            }

            if (_passed >= maxLines)
            {
                _suppressed++;
                return null;
            }

            _passed++;
            if (_suppressed > 0)
            {
                text = $"({_suppressed} Zeilen unterdrückt) {text}";
                _suppressed = 0;
            }

            return text;
        }
    }

    /// <summary>Kürzt <paramref name="text"/> auf <paramref name="maxLength"/> Zeichen.</summary>
    /// <param name="text">Text.</param>
    /// <param name="maxLength">Höchstlänge.</param>
    /// <returns>Der gekürzte Text.</returns>
    public static string Shorten(string text, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Length <= maxLength ? text : string.Concat(text.AsSpan(0, maxLength - 1), "…");
    }
}
