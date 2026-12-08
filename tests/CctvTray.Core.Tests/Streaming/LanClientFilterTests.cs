using System.Net;
using CctvTray.Core.Streaming;

namespace CctvTray.Core.Tests.Streaming;

public class LanClientFilterTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("127.12.0.5")]
    [InlineData("10.0.0.1")]
    [InlineData("10.255.255.254")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.1")]
    [InlineData("192.168.178.20")]
    [InlineData("169.254.10.10")]
    [InlineData("::1")]
    [InlineData("fc00::1")]
    [InlineData("fd12:3456::1")]
    [InlineData("fe80::1")]
    [InlineData("febf::1")]
    [InlineData("::ffff:192.168.1.5")]
    [InlineData("::ffff:127.0.0.1")]
    public void Allows_LocalAddresses(string address)
    {
        Assert.True(LanClientFilter.IsAllowed(IPAddress.Parse(address)));
    }

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("100.64.0.1")]
    [InlineData("172.15.0.1")]
    [InlineData("172.32.0.1")]
    [InlineData("192.169.0.1")]
    [InlineData("2001:db8::1")]
    [InlineData("fec0::1")]
    [InlineData("::ffff:8.8.8.8")]
    public void Rejects_PublicAddresses(string address)
    {
        Assert.False(LanClientFilter.IsAllowed(IPAddress.Parse(address)));
    }

    [Fact]
    public void Rejects_Null()
    {
        Assert.False(LanClientFilter.IsAllowed(null));
    }
}
