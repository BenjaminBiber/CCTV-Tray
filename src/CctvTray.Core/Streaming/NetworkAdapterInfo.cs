using System.Net;

namespace CctvTray.Core.Streaming;

/// <summary>Abstrakte Sicht auf eine Netzwerkschnittstelle, damit die Adresswahl ohne echte Hardware testbar ist.</summary>
/// <param name="Name">Anzeigename der Schnittstelle.</param>
/// <param name="Kind">Art der Schnittstelle.</param>
/// <param name="IsUp">Ob die Schnittstelle verbunden ist.</param>
/// <param name="IPv4Addresses">Unicast-IPv4-Adressen der Schnittstelle.</param>
/// <param name="HasIPv4Gateway">Ob ein IPv4-Gateway eingetragen ist.</param>
public sealed record NetworkAdapterInfo(
    string Name,
    NetworkAdapterKind Kind,
    bool IsUp,
    IReadOnlyList<IPAddress> IPv4Addresses,
    bool HasIPv4Gateway);
