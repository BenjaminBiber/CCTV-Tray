namespace CctvTray.Core.Streaming;

/// <summary>Art einer Netzwerkschnittstelle, soweit sie für die Wahl der LAN-Adresse zählt.</summary>
public enum NetworkAdapterKind
{
    /// <summary>Kabelgebundenes Ethernet.</summary>
    Ethernet,

    /// <summary>WLAN.</summary>
    Wireless,

    /// <summary>Loopback.</summary>
    Loopback,

    /// <summary>Tunnel (VPN, Teredo usw.).</summary>
    Tunnel,

    /// <summary>Sonstige.</summary>
    Other,
}
