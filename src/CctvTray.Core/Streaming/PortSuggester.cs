namespace CctvTray.Core.Streaming;

/// <summary>Schlägt bei belegtem Port den nächsten freien vor.</summary>
public static class PortSuggester
{
    /// <summary>Kleinster erlaubter Port.</summary>
    public const int MinPort = 1024;

    /// <summary>Größter erlaubter Port.</summary>
    public const int MaxPort = 65535;

    /// <summary>Wie viele Ports nach dem belegten höchstens geprüft werden.</summary>
    public const int MaxAttempts = 100;

    /// <summary>Sucht ab <paramref name="busyPort"/> + 1 aufwärts den ersten freien Port.</summary>
    /// <param name="busyPort">Belegter Port.</param>
    /// <param name="isFree">Prüft, ob ein Port frei ist.</param>
    /// <returns>Der freie Port oder <c>null</c>, wenn innerhalb von <see cref="MaxAttempts"/> keiner frei ist.</returns>
    public static int? NextFree(int busyPort, Func<int, bool> isFree)
    {
        ArgumentNullException.ThrowIfNull(isFree);
        var port = Math.Max(busyPort, MinPort - 1);
        for (var i = 0; i < MaxAttempts; i++)
        {
            port++;
            if (port > MaxPort)
            {
                port = MinPort;
            }

            if (port != busyPort && isFree(port))
            {
                return port;
            }
        }

        return null;
    }
}
