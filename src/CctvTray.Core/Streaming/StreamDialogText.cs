namespace CctvTray.Core.Streaming;

/// <summary>Texte und Freigaben des Dialogs „Meine Kamera streamen…“ abhängig vom Sendezustand.</summary>
public static class StreamDialogText
{
    /// <summary>Meldung, wenn DirectShow keine Webcam meldet.</summary>
    public const string NoCamera = "Keine Kamera gefunden";

    /// <summary>Eintrag „ohne Ton“ in der Mikrofon-Auswahl.</summary>
    public const string NoAudio = "Kein Ton";

    /// <summary>Hinweis zur Windows-Firewall vor dem ersten Senden.</summary>
    public const string FirewallHint =
        "Beim ersten Senden fragt Windows nach einer Firewall-Freigabe – bitte nur für private Netzwerke erlauben.";

    /// <summary>Beschriftung des Start-/Stopp-Knopfs.</summary>
    /// <param name="state">Sendezustand.</param>
    /// <returns>„Senden starten“, „Startet…“, „Senden stoppen“ oder „Stoppt…“.</returns>
    public static string ToggleText(StreamSessionState state) => state switch
    {
        StreamSessionState.Starting => "Startet…",
        StreamSessionState.Live => "Senden stoppen",
        StreamSessionState.Stopping => "Stoppt…",
        _ => "Senden starten",
    };

    /// <summary>Ob der Start-/Stopp-Knopf bedienbar ist.</summary>
    /// <param name="state">Sendezustand.</param>
    /// <param name="hasSource">Eine Webcam (oder die Testquelle) steht bereit.</param>
    /// <returns><see langword="true"/>, wenn ein Klick etwas bewirkt.</returns>
    public static bool CanToggle(StreamSessionState state, bool hasSource) => state switch
    {
        StreamSessionState.Live => true,
        StreamSessionState.Stopped or StreamSessionState.Failed => hasSource,
        _ => false,
    };

    /// <summary>Meldung bei belegtem Port.</summary>
    /// <param name="port">Belegter Port.</param>
    /// <param name="suggestion">Nächster freier Port; <c>null</c>, wenn keiner gefunden wurde.</param>
    /// <returns>Die Meldung für die Hinweiszeile.</returns>
    public static string PortBusy(int port, int? suggestion) => suggestion is { } next
        ? $"Port {port} ist belegt. Port {next} ist frei."
        : $"Port {port} ist belegt.";
}
