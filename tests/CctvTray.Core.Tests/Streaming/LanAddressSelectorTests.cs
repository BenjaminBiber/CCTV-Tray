using System.Net;
using CctvTray.Core.Streaming;

namespace CctvTray.Core.Tests.Streaming;

public class LanAddressSelectorTests
{
    private static NetworkAdapterInfo Adapter(string name, NetworkAdapterKind kind, string ip, bool gateway = true, bool up = true) =>
        new(name, kind, up, [IPAddress.Parse(ip)], gateway);

    [Fact]
    public void PrefersEthernetWithGatewayOverWireless()
    {
        var adapters = new[]
        {
            Adapter("WLAN", NetworkAdapterKind.Wireless, "192.168.1.30"),
            Adapter("Ethernet", NetworkAdapterKind.Ethernet, "192.168.1.20"),
        };

        var result = LanAddressSelector.Select(adapters);

        Assert.Equal(["192.168.1.20", "192.168.1.30"], result.Select(r => r.Address.ToString()));
        Assert.Equal("Ethernet", LanAddressSelector.SelectPreferred(adapters)!.AdapterName);
    }

    [Fact]
    public void IgnoresLoopbackTunnelDownAndAdaptersWithoutGateway()
    {
        var adapters = new[]
        {
            Adapter("Loopback", NetworkAdapterKind.Loopback, "127.0.0.1"),
            Adapter("VPN", NetworkAdapterKind.Tunnel, "10.8.0.2"),
            Adapter("vEthernet (WSL)", NetworkAdapterKind.Ethernet, "172.20.0.1", gateway: false),
            Adapter("Ethernet 2", NetworkAdapterKind.Ethernet, "192.168.5.5", up: false),
            Adapter("WLAN", NetworkAdapterKind.Wireless, "192.168.1.30"),
        };

        var result = LanAddressSelector.Select(adapters);

        var only = Assert.Single(result);
        Assert.Equal("WLAN", only.AdapterName);
    }

    [Fact]
    public void NoCandidate_ReturnsNull()
    {
        Assert.Null(LanAddressSelector.SelectPreferred([Adapter("Loopback", NetworkAdapterKind.Loopback, "127.0.0.1")]));
    }

    [Fact]
    public void ReadSystemAdapters_DoesNotThrow()
    {
        Assert.NotNull(LanAddressSelector.ReadSystemAdapters());
    }
}
