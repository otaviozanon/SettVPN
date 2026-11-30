using SettVpn.Domain.Servers;
using SettVpn.Infrastructure.Networking;
using SettVpn.Infrastructure.Xray;
using SettVpn.Xray;

namespace SettVpn.Tests.Xray;

public sealed class ServerStabilityTesterTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"settvpn-stability-{Guid.NewGuid():N}");

    [Fact]
    public async Task Fails_when_the_executable_is_missing()
    {
        var tester = new ServerStabilityTester(Path.Combine(_directory, "nope.exe"), _directory);

        var result = await tester.TestAsync(
            Vless(),
            23000,
            23001,
            TimeSpan.FromSeconds(2),
            CancellationToken.None);

        Assert.False(result.Stable);
        Assert.False(string.IsNullOrEmpty(result.FailReason));
    }

    [Fact]
    public async Task Fails_when_the_config_is_rejected()
    {
        var tester = new ServerStabilityTester(Path.Combine(_directory, "nope.exe"), _directory);

        var result = await tester.TestAsync(
            Vless() with { Parameters = "type=xhttp" },
            23000,
            23001,
            TimeSpan.FromSeconds(2),
            CancellationToken.None);

        Assert.False(result.Stable);
        Assert.Contains("xhttp", result.FailReason!, StringComparison.OrdinalIgnoreCase);
    }

    private static VlessConfig Vless() => new()
    {
        Uuid = "123e4567-e89b-12d3-a456-426614174000",
        Host = "127.0.0.1",
        Port = 1,
        Name = "test",
        RawUri = "vless://x",
    };

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}

public sealed class WireFormatTests
{
    [Fact]
    public void Builds_the_same_minimal_tls_client_hello()
    {
        var hello = TlsClientHello.Create();

        Assert.Equal(50, hello.Length);
        Assert.Equal(0x16, hello[0]);
        Assert.Equal(0x03, hello[1]);
        Assert.Equal(0x01, hello[2]);
        Assert.Equal(0x00, hello[3]);
        Assert.Equal(0x2D, hello[4]);
        Assert.Equal(0x01, hello[5]);
        Assert.Equal(0x29, hello[8]);
        Assert.Equal(0x03, hello[9]);
        Assert.Equal(0x03, hello[10]);
        Assert.Equal(0x00, hello[43]);
        Assert.Equal(0x02, hello[45]);
        Assert.Equal(0x2F, hello[47]);
        Assert.Equal(0x01, hello[48]);
        Assert.Equal(0x00, hello[49]);
    }

    [Fact]
    public void Builds_a_dns_a_query()
    {
        var query = DnsQuery.Build("example.com");

        Assert.Equal(29, query.Length);
        Assert.Equal(0x12, query[0]);
        Assert.Equal(0x34, query[1]);
        Assert.Equal(0x01, query[2]);
        Assert.Equal(0x00, query[3]);
        Assert.Equal(0x00, query[^4]);
        Assert.Equal(0x01, query[^3]);
        Assert.Equal(0x00, query[^2]);
        Assert.Equal(0x01, query[^1]);
    }

    [Fact]
    public void Wraps_a_payload_in_the_socks_udp_header()
    {
        var payload = new byte[] { 1, 2, 3 };
        var packet = DnsQuery.BuildUdpPacket(System.Net.IPAddress.Parse("8.8.8.8"), 53, payload);

        Assert.Equal(13, packet.Length);
        Assert.Equal(1, packet[3]);
        Assert.Equal(new byte[] { 8, 8, 8, 8 }, packet[4..8]);
        Assert.Equal(0, packet[8]);
        Assert.Equal(53, packet[9]);
        Assert.Equal(payload, packet[10..]);
    }
}

