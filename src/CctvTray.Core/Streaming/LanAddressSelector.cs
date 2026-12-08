using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace CctvTray.Core.Streaming;

/// <summary>Wählt die LAN-IPv4-Adressen, unter denen der Stream erreichbar sein soll.</summary>
public static class LanAddressSelector
{
    /// <summary>
    /// Liefert alle geeigneten Adressen: Schnittstelle verbunden, nicht Loopback/Tunnel, mit IPv4-Gateway.
    /// Ethernet steht vor WLAN, WLAN vor Sonstigen; die Reihenfolge innerhalb einer Art bleibt erhalten.
    /// </summary>
    /// <param name="adapters">Die Netzwerkschnittstellen.</param>
    /// <returns>Kandidaten, die bevorzugte zuerst.</returns>
    public static IReadOnlyList<LanAddress> Select(IEnumerable<NetworkAdapterInfo> adapters)
    {
        ArgumentNullException.ThrowIfNull(adapters);
        return adapters
            .Where(a => a.IsUp && a.HasIPv4Gateway && a.Kind is not (NetworkAdapterKind.Loopback or NetworkAdapterKind.Tunnel))
            .SelectMany(a => a.IPv4Addresses
                .Where(ip => ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                .Select(ip => new LanAddress(ip, a.Name, a.Kind)))
            .OrderBy(c => Rank(c.Kind))
            .ToList();
    }

    /// <summary>Liefert die bevorzugte Adresse oder <c>null</c>, wenn es keine gibt.</summary>
    /// <param name="adapters">Die Netzwerkschnittstellen.</param>
    /// <returns>Die bevorzugte Adresse.</returns>
    public static LanAddress? SelectPreferred(IEnumerable<NetworkAdapterInfo> adapters) =>
        Select(adapters).FirstOrDefault();

    /// <summary>Liest die Netzwerkschnittstellen dieses Rechners.</summary>
    /// <returns>Die Schnittstellen in abstrakter Form.</returns>
    public static IReadOnlyList<NetworkAdapterInfo> ReadSystemAdapters()
    {
        var result = new List<NetworkAdapterInfo>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            var props = nic.GetIPProperties();
            result.Add(new NetworkAdapterInfo(
                nic.Name,
                MapKind(nic.NetworkInterfaceType),
                nic.OperationalStatus == OperationalStatus.Up,
                props.UnicastAddresses
                    .Select(u => u.Address)
                    .Where(ip => ip.AddressFamily == AddressFamily.InterNetwork)
                    .ToList(),
                props.GatewayAddresses.Any(g =>
                    g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))));
        }

        return result;
    }

    private static NetworkAdapterKind MapKind(NetworkInterfaceType type) => type switch
    {
        NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetT
            or NetworkInterfaceType.FastEthernetFx or NetworkInterfaceType.Ethernet3Megabit => NetworkAdapterKind.Ethernet,
        NetworkInterfaceType.Wireless80211 => NetworkAdapterKind.Wireless,
        NetworkInterfaceType.Loopback => NetworkAdapterKind.Loopback,
        NetworkInterfaceType.Tunnel => NetworkAdapterKind.Tunnel,
        _ => NetworkAdapterKind.Other,
    };

    private static int Rank(NetworkAdapterKind kind) => kind switch
    {
        NetworkAdapterKind.Ethernet => 0,
        NetworkAdapterKind.Wireless => 1,
        _ => 2,
    };
}
