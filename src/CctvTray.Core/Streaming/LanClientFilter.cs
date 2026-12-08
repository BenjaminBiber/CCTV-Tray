using System.Net;
using System.Net.Sockets;

namespace CctvTray.Core.Streaming;

/// <summary>Entscheidet, ob eine Client-Adresse aus dem lokalen Netz stammt und den Stream abrufen darf.</summary>
public static class LanClientFilter
{
    /// <summary>
    /// Erlaubt Loopback (127/8, ::1), RFC 1918 (10/8, 172.16/12, 192.168/16), Link-Local (169.254/16, fe80::/10)
    /// und IPv6-ULA (fc00::/7); IPv4-mapped IPv6-Adressen werden als IPv4 geprüft.
    /// </summary>
    /// <param name="address">Remote-Adresse des Clients.</param>
    /// <returns><c>true</c>, wenn die Adresse zugelassen ist.</returns>
    public static bool IsAllowed(IPAddress? address)
    {
        if (address is null)
        {
            return false;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            Span<byte> b = stackalloc byte[4];
            address.TryWriteBytes(b, out _);
            return b[0] == 127
                || b[0] == 10
                || (b[0] == 172 && (b[1] & 0xF0) == 16)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254);
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (IPAddress.IPv6Loopback.Equals(address))
            {
                return true;
            }

            Span<byte> b = stackalloc byte[16];
            address.TryWriteBytes(b, out _);
            return (b[0] & 0xFE) == 0xFC
                || (b[0] == 0xFE && (b[1] & 0xC0) == 0x80);
        }

        return false;
    }
}
