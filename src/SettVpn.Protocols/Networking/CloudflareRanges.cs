using System.Net;
using System.Net.Sockets;

namespace SettVpn.Protocols.Networking;

/// <summary>Port of Test-CloudflareIp. Only IPv4 literals are checked.</summary>
public static class CloudflareRanges
{
    public static bool Matches(string? ipAddress)
    {
        if (!IPAddress.TryParse(ipAddress, out var address) || address.AddressFamily != AddressFamily.InterNetwork)
        {
            return false;
        }

        var bytes = address.GetAddressBytes();
        int a = bytes[0];
        int b = bytes[1];

        return (a, b) switch
        {
            (104, >= 16 and <= 31) => true,
            (172, >= 64 and <= 71) => true,
            (162, 158 or 159) => true,
            (173, 245) => true,
            (141, 101) => true,
            (188, 114) => true,
            (190, 93) => true,
            (197, 234) => true,
            (198, 41) => true,
            _ => false,
        };
    }
}
