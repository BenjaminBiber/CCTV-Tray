using System.Collections.Frozen;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CctvTray.Core.Bridge;

/// <summary>
/// Schreibt und liest Bridge-Nachrichten (<c>contracts/webview-bridge.md</c>, research.md › R14).
/// Unbekannte oder ungültige Nachrichten werden gemeldet, nie mit einer Exception beantwortet.
/// </summary>
public static class BridgeProtocol
{
    /// <summary>Protokollversion (<c>v</c>).</summary>
    public const int Version = 1;

    /// <summary>Höchstlänge einer <c>log</c>-Meldung im Protokoll in Bytes (UTF-8).</summary>
    public const int MaxLogBytes = 4096;

    private const string Ellipsis = "…";

    private static readonly FrozenSet<string> KnownWebTypes = typeof(WebMessage)
        .GetCustomAttributes<JsonDerivedTypeAttribute>()
        .Select(a => (string)a.TypeDiscriminator!)
        .ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// Serialisiert eine Nachricht an die Web-Oberfläche für <c>PostWebMessageAsJson</c>.
    /// </summary>
    /// <param name="message">Die Nachricht.</param>
    /// <returns>JSON-Objekt mit <c>type</c>, <c>v</c> und den Feldern der Nachricht.</returns>
    public static string Serialize(HostMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return JsonSerializer.Serialize(message, BridgeJsonContext.Default.HostMessage);
    }

    /// <summary>
    /// Liest eine Nachricht der Web-Oberfläche (<c>WebMessageAsJson</c>).
    /// </summary>
    /// <param name="json">Das empfangene JSON.</param>
    /// <returns>Status, Nachricht und gelesener Typ; wirft nie.</returns>
    public static BridgeParseResult Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Invalid(null, "leer");
        }

        string type;
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Invalid(null, "kein Objekt");
            }

            if (!root.TryGetProperty("type", out var typeElement) || typeElement.ValueKind != JsonValueKind.String)
            {
                return Invalid(null, "type fehlt");
            }

            type = typeElement.GetString()!;
            if (!root.TryGetProperty("v", out var versionElement)
                || versionElement.ValueKind != JsonValueKind.Number
                || !versionElement.TryGetInt32(out var version)
                || version != Version)
            {
                return Invalid(type, "v ist nicht 1");
            }
        }
        catch (JsonException)
        {
            return Invalid(null, "kein JSON");
        }

        if (!KnownWebTypes.Contains(type))
        {
            return new BridgeParseResult(BridgeParseStatus.UnknownType, null, type, null);
        }

        try
        {
            var message = JsonSerializer.Deserialize(json, BridgeJsonContext.Default.WebMessage);
            return message is null
                ? Invalid(type, "leer")
                : new BridgeParseResult(BridgeParseStatus.Ok, message, type, null);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            return Invalid(type, "Felder ungültig");
        }
    }

    /// <summary>
    /// Kürzt einen Text auf höchstens <paramref name="maxBytes"/> Bytes UTF-8 und hängt „…“ an,
    /// wenn gekürzt wurde. Zeichen werden nicht zerteilt.
    /// </summary>
    /// <param name="text">Der Text.</param>
    /// <param name="maxBytes">Höchstlänge in Bytes einschließlich „…“.</param>
    public static string TruncateUtf8(string text, int maxBytes = MaxLogBytes)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxBytes, Encoding.UTF8.GetByteCount(Ellipsis));
        if (Encoding.UTF8.GetByteCount(text) <= maxBytes)
        {
            return text;
        }

        var budget = maxBytes - Encoding.UTF8.GetByteCount(Ellipsis);
        var builder = new StringBuilder();
        var used = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            used += rune.Utf8SequenceLength;
            if (used > budget)
            {
                break;
            }

            builder.Append(rune.ToString());
        }

        return builder.Append(Ellipsis).ToString();
    }

    private static BridgeParseResult Invalid(string? type, string error) =>
        new(BridgeParseStatus.Invalid, null, type, error);
}
