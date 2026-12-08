namespace CctvTray.Core.Bridge;

/// <summary>Ergebnis beim Lesen einer Nachricht der Web-Oberfläche.</summary>
public enum BridgeParseStatus
{
    /// <summary>Die Nachricht ist gültig und hat einen bekannten Typ.</summary>
    Ok,

    /// <summary>Die Nachricht ist gültig, aber ihr <c>type</c> ist unbekannt.</summary>
    UnknownType,

    /// <summary>Die Nachricht ist kein gültiges Bridge-Objekt (JSON, <c>v</c>, <c>type</c> oder Felder).</summary>
    Invalid,
}
