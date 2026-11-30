using System.Net;
using System.Net.Sockets;
using System.Text;

namespace SettVpn.Infrastructure.Networking;

/// <summary>Minimal SOCKS5 client used by the tunnel probes (no auth, CONNECT and UDP ASSOCIATE).</summary>
public static class Socks5Client
{
    public static async Task<TcpClient> ConnectTcpAsync(
        int socksPort,
        string host,
        int port,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var client = new TcpClient();

        try
        {
            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(timeout);

            await client.ConnectAsync(IPAddress.Loopback, socksPort, timeoutSource.Token).ConfigureAwait(false);
            var stream = client.GetStream();

            await stream.WriteAsync(new byte[] { 5, 1, 0 }, timeoutSource.Token).ConfigureAwait(false);
            var greeting = new byte[2];
            await ReadExactAsync(stream, greeting, timeoutSource.Token).ConfigureAwait(false);
            if (greeting[0] != 5 || greeting[1] != 0)
            {
                throw new IOException($"SOCKS greeting rejected ({greeting[1]})");
            }

            var request = BuildConnectRequest(host, port);
            await stream.WriteAsync(request, timeoutSource.Token).ConfigureAwait(false);

            var header = new byte[4];
            await ReadExactAsync(stream, header, timeoutSource.Token).ConfigureAwait(false);
            if (header[0] != 5 || header[1] != 0)
            {
                throw new IOException($"SOCKS connect failed ({header[1]})");
            }

            await DrainBindAddressAsync(stream, header[3], timeoutSource.Token).ConfigureAwait(false);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    /// <summary>SOCKS5 UDP ASSOCIATE + DNS A query; returns true when any datagram comes back.</summary>
    public static async Task<bool> UdpDnsQueryAsync(
        int socksPort,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, socksPort, timeoutSource.Token).ConfigureAwait(false);
        var stream = tcp.GetStream();

        await stream.WriteAsync(new byte[] { 5, 1, 0 }, timeoutSource.Token).ConfigureAwait(false);
        var greeting = new byte[2];
        await ReadExactAsync(stream, greeting, timeoutSource.Token).ConfigureAwait(false);
        if (greeting[0] != 5 || greeting[1] != 0)
        {
            return false;
        }

        await stream.WriteAsync(new byte[] { 5, 3, 0, 1, 0, 0, 0, 0, 0, 0 }, timeoutSource.Token).ConfigureAwait(false);

        var header = new byte[4];
        await ReadExactAsync(stream, header, timeoutSource.Token).ConfigureAwait(false);
        if (header[0] != 5 || header[1] != 0)
        {
            return false;
        }

        var endpoint = await ReadBoundEndpointAsync(stream, header[3], timeoutSource.Token).ConfigureAwait(false);
        if (endpoint is null)
        {
            return false;
        }

        using var udp = new UdpClient();
        var address = endpoint.Address.Equals(IPAddress.Any) ? IPAddress.Loopback : endpoint.Address;
        udp.Connect(address, endpoint.Port);

        var packet = DnsQuery.BuildUdpPacket(IPAddress.Parse("8.8.8.8"), 53, DnsQuery.Build("example.com"));
        await udp.SendAsync(packet, timeoutSource.Token).ConfigureAwait(false);

        var received = await udp.ReceiveAsync(timeoutSource.Token).ConfigureAwait(false);
        return received.Buffer.Length > 0;
    }

    private static byte[] BuildConnectRequest(string host, int port)
    {
        if (IPAddress.TryParse(host, out var address))
        {
            var addr = address.GetAddressBytes();
            var request = new byte[4 + addr.Length + 2];
            request[0] = 5;
            request[1] = 1;
            request[2] = 0;
            request[3] = (byte)(addr.Length == 4 ? 1 : 4);
            addr.CopyTo(request, 4);
            request[^2] = (byte)(port >> 8);
            request[^1] = (byte)(port & 0xFF);
            return request;
        }

        var domain = Encoding.ASCII.GetBytes(host);
        var hostRequest = new byte[4 + 1 + domain.Length + 2];
        hostRequest[0] = 5;
        hostRequest[1] = 1;
        hostRequest[2] = 0;
        hostRequest[3] = 3;
        hostRequest[4] = (byte)domain.Length;
        domain.CopyTo(hostRequest, 5);
        hostRequest[^2] = (byte)(port >> 8);
        hostRequest[^1] = (byte)(port & 0xFF);
        return hostRequest;
    }

    private static async Task DrainBindAddressAsync(Stream stream, byte addressType, CancellationToken cancellationToken)
    {
        var length = addressType switch
        {
            1 => 4 + 2,
            3 => -1,
            4 => 16 + 2,
            _ => throw new IOException($"Unknown SOCKS address type {addressType}"),
        };

        if (length == -1)
        {
            var size = new byte[1];
            await ReadExactAsync(stream, size, cancellationToken).ConfigureAwait(false);
            length = size[0] + 2;
        }

        await ReadExactAsync(stream, new byte[length], cancellationToken).ConfigureAwait(false);
    }

    private static async Task<IPEndPoint?> ReadBoundEndpointAsync(Stream stream, byte addressType, CancellationToken cancellationToken)
    {
        switch (addressType)
        {
            case 1:
            {
                var buffer = new byte[4 + 2];
                await ReadExactAsync(stream, buffer, cancellationToken).ConfigureAwait(false);
                return new IPEndPoint(new IPAddress(buffer.AsSpan(0, 4)), ReadPort(buffer, 4));
            }

            case 3:
            {
                var size = new byte[1];
                await ReadExactAsync(stream, size, cancellationToken).ConfigureAwait(false);
                var buffer = new byte[size[0] + 2];
                await ReadExactAsync(stream, buffer, cancellationToken).ConfigureAwait(false);
                var host = Encoding.ASCII.GetString(buffer, 0, size[0]);
                return IPAddress.TryParse(host, out var address)
                    ? new IPEndPoint(address, ReadPort(buffer, size[0]))
                    : null;
            }

            case 4:
            {
                var buffer = new byte[16 + 2];
                await ReadExactAsync(stream, buffer, cancellationToken).ConfigureAwait(false);
                return new IPEndPoint(new IPAddress(buffer.AsSpan(0, 16)), ReadPort(buffer, 16));
            }

            default:
                return null;
        }
    }

    private static int ReadPort(byte[] buffer, int offset) => (buffer[offset] << 8) | buffer[offset + 1];

    private static async Task ReadExactAsync(Stream stream, byte[] buffer, CancellationToken cancellationToken)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset), cancellationToken).ConfigureAwait(false);
            if (read <= 0)
            {
                throw new EndOfStreamException("SOCKS stream closed");
            }

            offset += read;
        }
    }
}
