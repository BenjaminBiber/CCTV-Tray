using System.Net;

namespace CctvTray.Core.Streaming;

/// <summary>Eine wählbare LAN-Adresse für den Stream-Server.</summary>
/// <param name="Address">IPv4-Adresse.</param>
/// <param name="AdapterName">Name der Schnittstelle (für die Auswahl im Dialog).</param>
/// <param name="Kind">Art der Schnittstelle.</param>
public sealed record LanAddress(IPAddress Address, string AdapterName, NetworkAdapterKind Kind);
