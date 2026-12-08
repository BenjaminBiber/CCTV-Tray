namespace CctvTray.App.Platform;

/// <summary>
/// Debug-Argumente, die auch im Release-Build mit <c>CCTVTRAY_DEV=1</c> gelten (z. B. für <c>tools/verify-stream.ps1</c>).
/// Einige werden von einer zweiten Instanz an die laufende weitergeleitet.
/// </summary>
public static class DevMode
{
    /// <summary>Umgebungsvariable, die die Debug-Argumente im Release-Build freischaltet.</summary>
    public const string Variable = "CCTVTRAY_DEV";

    /// <summary>Testbild statt Webcam senden.</summary>
    public const string StreamTestSourceArgument = "--dev-stream-testsrc";

    /// <summary>Direkt nach dem Start eine Sendung starten; bei laufender Instanz dorthin weitergeleitet.</summary>
    public const string StreamStartArgument = "--dev-stream-start";

    /// <summary>Laufende Sendung stoppen (an die laufende Instanz weitergeleitet).</summary>
    public const string StreamStopArgument = "--dev-stream-stop";

    /// <summary>Standby simulieren (an die laufende Instanz weitergeleitet).</summary>
    public const string StreamSuspendArgument = "--dev-stream-suspend";

    /// <summary>Laufende Instanz regulär beenden (an die laufende Instanz weitergeleitet).</summary>
    public const string ExitArgument = "--dev-exit";

    /// <summary>Argumente, die eine zweite Instanz an die erste weiterleitet.</summary>
    public static IReadOnlyList<string> ForwardedArguments { get; } = [StreamStartArgument, StreamStopArgument, StreamSuspendArgument, ExitArgument];

    /// <summary>Debug-Argumente sind freigeschaltet (Debug-Build oder <c>CCTVTRAY_DEV=1</c>).</summary>
    public static bool IsEnabled =>
#if DEBUG
        true;
#else
        Environment.GetEnvironmentVariable(Variable) == "1";
#endif

    /// <summary>Liefert das erste weiterzuleitende Argument oder <c>null</c>.</summary>
    /// <param name="args">Kommandozeile der zweiten Instanz.</param>
    /// <returns>Das Argument, das als Nachricht an die erste Instanz geht.</returns>
    public static string? ForwardedMessage(IEnumerable<string> args) =>
        IsEnabled ? args.FirstOrDefault(arg => ForwardedArguments.Contains(arg)) : null;
}
