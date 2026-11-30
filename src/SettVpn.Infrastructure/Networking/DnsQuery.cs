using System.Text;

namespace SettVpn.Infrastructure.Networking;

/// <summary>Port of Build-DnsQuery + the SOCKS UDP header used by Test-V2RayUdp.</summary>
public static class DnsQuery
{
    public static byte[] Build(string name = "example.com")
    {
        var query = new List<byte>
        {
            0x12, 0x34, // ID
            0x01, 0x00, // flags: RD
            0x00, 0x01, // QDCOUNT
            0x00, 0x00, // ANCOUNT
            0x00, 0x00, // NSCOUNT
            0x00, 0x00, // ARCOUNT
        };

        foreach (var label in name.Split('.'))
        {
            var bytes = Encoding.ASCII.GetBytes(label);
            query.Add((byte)bytes.Length);
            query.AddRange(bytes);
        }

        query.Add(0x00);
        query.Add(0x00);
        query.Add(0x01); // QTYPE = A
        query.Add(0x00);
        query.Add(0x01); // QCLASS = IN
        return query.ToArray();
    }

    /// <summary>SOCKS5 UDP request header: RSV RSV FRAG ATYP + IPv4 + port + payload.</summary>
    public static byte[] BuildUdpPacket(System.Net.IPAddress destination, int port, byte[] payload)
    {
        var address = destination.GetAddressBytes();
        var packet = new byte[10 + payload.Length];
        packet[3] = 1;
        address.CopyTo(packet, 4);
        packet[8] = (byte)(port >> 8);
        packet[9] = (byte)(port & 0xFF);
        payload.CopyTo(packet, 10);
        return packet;
    }
}
