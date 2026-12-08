namespace CctvTray.Core.Streaming;

/// <summary>Texte des Tray-Icons während des Sendens (spec 002 FR-108, contracts/ui-contract.md › Tray-Icon).</summary>
public static class StreamTrayText
{
    /// <summary>Titel der Benachrichtigung, wenn die Sendung ausfällt.</summary>
    public const string FailedTitle = "Senden beendet";

    /// <summary>Titel der Benachrichtigung nach „Stream-Link kopieren“.</summary>
    public const string LinkCopiedTitle = "Stream-Link kopiert";

    /// <summary>Tooltip während der Sendung.</summary>
    /// <param name="viewers">Zahl der Zuschauer.</param>
    /// <returns>Text wie <c>CCTV Tray – Sendet (2 Zuschauer)</c>.</returns>
    public static string ToolTip(int viewers) => $"CCTV Tray – Sendet ({viewers} Zuschauer)";

    /// <summary>Ob Icon, Tooltip und Menü den Sendezustand zeigen.</summary>
    /// <param name="state">Sendezustand.</param>
    /// <returns><see langword="true"/> nur bei <see cref="StreamSessionState.Live"/>.</returns>
    public static bool ShowsLive(StreamSessionState state) => state == StreamSessionState.Live;

    /// <summary>Text der Benachrichtigung bei <see cref="StreamSessionState.Failed"/>.</summary>
    /// <param name="reason">Grund aus der Sitzung; leer, wenn keiner bekannt ist.</param>
    /// <returns>Der Grund bzw. ein allgemeiner Satz.</returns>
    public static string FailedText(string? reason) =>
        string.IsNullOrWhiteSpace(reason) ? "Die Sendung ist unerwartet beendet worden." : reason;
}
