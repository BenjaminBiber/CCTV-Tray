namespace CctvTray.Core.Bridge;

/// <summary>Web → Host <c>log</c>: Meldung der Web-Oberfläche für das Protokoll.</summary>
/// <param name="Level"><c>debug</c>, <c>info</c>, <c>warn</c> oder <c>error</c>.</param>
/// <param name="Message">Meldungstext.</param>
/// <param name="Stack">Stacktrace, falls vorhanden.</param>
public sealed record LogMessage(string Level, string Message, string? Stack) : WebMessage;
