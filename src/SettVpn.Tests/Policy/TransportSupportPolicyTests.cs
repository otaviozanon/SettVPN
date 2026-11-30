using SettVpn.Domain.Servers;
using SettVpn.Protocols.Policy;

namespace SettVpn.Tests.Policy;

public sealed class TransportSupportPolicyTests
{
    [Theory]
    [InlineData("type=grpc")]
    [InlineData("type=xhttp")]
    [InlineData("security=tls&type=GRPC")]
    public void Rejects_unsupported_transports(string parameters)
    {
        var config = new VlessConfig
        {
            Uuid = "123e4567-e89b-12d3-a456-426614174000",
            Host = "x.com",
            Port = 443,
            Parameters = parameters,
            Name = "x",
            RawUri = "vless://x",
        };

        Assert.False(TransportSupportPolicy.IsSupported(config));
    }

    [Theory]
    [InlineData("security=reality")]
    [InlineData("type=ws&security=tls")]
    [InlineData("")]
    public void Accepts_supported_transports(string parameters)
    {
        var config = new VlessConfig
        {
            Uuid = "123e4567-e89b-12d3-a456-426614174000",
            Host = "x.com",
            Port = 443,
            Parameters = parameters,
            Name = "x",
            RawUri = "vless://x",
        };

        Assert.True(TransportSupportPolicy.IsSupported(config));
    }

    [Theory]
    [InlineData("tcp", true)]
    [InlineData("ws", true)]
    [InlineData("grpc", false)]
    [InlineData("http", false)]
    public void Checks_vmess_network_instead_of_params(string network, bool expected)
    {
        var config = new VmessConfig
        {
            Uuid = "123e4567-e89b-12d3-a456-426614174000",
            Host = "x.com",
            Port = 443,
            Network = network,
            Name = "v",
            RawUri = "vmess://x",
        };

        Assert.Equal(expected, TransportSupportPolicy.IsSupported(config));
    }
}
