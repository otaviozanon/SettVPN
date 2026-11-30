using System.Net;
using System.Net.Sockets;
using SettVpn.Infrastructure.Networking;

namespace SettVpn.Tests.Networking;

public sealed class NetworkPrimitivesTests
{
    [Fact]
    public void Finds_a_free_port_in_range()
    {
        var port = PortAllocator.FindFree(19950);

        Assert.InRange(port, 19950, 20149);
    }

    [Fact]
    public void Honors_excluded_ports()
    {
        var first = PortAllocator.FindFree(19950);
        var second = PortAllocator.FindFree(19950, new[] { first });

        Assert.NotEqual(first, second);
        Assert.InRange(second, 19950, 20149);
    }

    [Fact]
    public async Task Probe_detects_open_and_closed_ports()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        try
        {
            Assert.True(await PortProbe.IsOpenAsync(port, TimeSpan.FromSeconds(1)));
        }
        finally
        {
            listener.Stop();
        }

        Assert.False(await PortProbe.IsOpenAsync(port, TimeSpan.FromMilliseconds(300)));
    }

    [Fact]
    public async Task Tcp_ping_measures_a_listening_port_and_fails_on_closed()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var pinger = new TcpPinger();

        try
        {
            var ping = await pinger.PingAsync("127.0.0.1", port, TimeSpan.FromSeconds(1), CancellationToken.None);
            Assert.InRange(ping, 0, 9998);
        }
        finally
        {
            listener.Stop();
        }

        var dead = await pinger.PingAsync("127.0.0.1", port, TimeSpan.FromMilliseconds(300), CancellationToken.None);
        Assert.Equal(9999, dead);
    }

    [Fact]
    public async Task Resolves_localhost()
    {
        var result = await DnsResolver.ResolveAsync(["localhost", string.Empty]);

        Assert.True(result.ContainsKey("localhost"));
        Assert.NotEmpty(result["localhost"]);
    }

    [Fact]
    public async Task Empty_host_list_resolves_nothing()
    {
        Assert.Empty(await DnsResolver.ResolveAsync([]));
    }
}
