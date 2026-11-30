using SettVpn.Domain.Servers;
using SettVpn.Protocols.Links;

namespace SettVpn.Tests.Links;

public sealed class ServerLinkParserTests
{
    [Fact]
    public void Parses_vless_with_parameters_and_name()
    {
        var config = Assert.IsType<VlessConfig>(ServerLinkParser.Parse(
            "vless://123e4567-e89b-12d3-a456-426614174000@1.2.3.4:443?security=tls&type=ws#Server BR"));

        Assert.Equal("123e4567-e89b-12d3-a456-426614174000", config.Uuid);
        Assert.Equal("1.2.3.4", config.Host);
        Assert.Equal(443, config.Port);
        Assert.Equal("security=tls&type=ws", config.Parameters);
        Assert.Equal("Server BR", config.Name);
    }

    [Fact]
    public void Rejects_vless_with_invalid_uuid()
    {
        Assert.Null(ServerLinkParser.Parse("vless://not-a-uuid@1.2.3.4:443#Bad"));
    }

    [Fact]
    public void Unwraps_ipv6_hosts()
    {
        var vless = Assert.IsType<VlessConfig>(ServerLinkParser.Parse(
            "vless://123e4567-e89b-12d3-a456-426614174000@[2001:db8::1]:443?security=tls#IPv6"));
        Assert.Equal("2001:db8::1", vless.Host);

        var trojan = Assert.IsType<TrojanConfig>(ServerLinkParser.Parse(
            "trojan://pw@[2001:db8::2]:443#IPv6T"));
        Assert.Equal("2001:db8::2", trojan.Host);
        Assert.Equal(443, trojan.Port);
    }

    [Fact]
    public void Parses_shadowsocks_sip002_base64_and_plain_credentials()
    {
        var base64 = Assert.IsType<ShadowsocksConfig>(ServerLinkParser.Parse(
            "ss://YWVzLTI1Ni1nY206cGFzc3dvcmQxMjM=@2.3.4.5:8388#SS-Node"));
        Assert.Equal("aes-256-gcm", base64.Method);
        Assert.Equal("password123", base64.Password);

        var urlSafe = Assert.IsType<ShadowsocksConfig>(ServerLinkParser.Parse(
            "ss://Y2hhY2hhMjAtaWV0Zi1wb2x5MTMwNTpwYXNz@2.3.4.5:8388#SIP002"));
        Assert.Equal("chacha20-ietf-poly1305", urlSafe.Method);
        Assert.Equal("pass", urlSafe.Password);

        var plain = Assert.IsType<ShadowsocksConfig>(ServerLinkParser.Parse(
            "ss://aes-256-gcm:pw@2.3.4.7:8388#Plain"));
        Assert.Equal("aes-256-gcm", plain.Method);
        Assert.Equal("pw", plain.Password);
    }

    [Fact]
    public void Parses_shadowsocks_legacy_body()
    {
        var config = Assert.IsType<ShadowsocksConfig>(ServerLinkParser.Parse(
            "ss://YWVzLTEyOC1nY206cHdAMi4zLjQuNjo4Mzg5#Legacy"));

        Assert.Equal("aes-128-gcm", config.Method);
        Assert.Equal("pw", config.Password);
        Assert.Equal("2.3.4.6", config.Host);
        Assert.Equal(8389, config.Port);
        Assert.Equal("Legacy", config.Name);
    }

    [Fact]
    public void Falls_back_to_host_when_shadowsocks_has_no_name()
    {
        var config = Assert.IsType<ShadowsocksConfig>(ServerLinkParser.Parse(
            "ss://aes-256-gcm:pw@2.3.4.7:8388"));
        Assert.Equal("2.3.4.7", config.Name);
    }

    [Fact]
    public void Parses_vmess_json_with_defaults()
    {
        var config = Assert.IsType<VmessConfig>(ServerLinkParser.Parse(
            "vmess://eyJ2IjoiMiIsImFkZCI6IjUuNi43LjgiLCJwb3J0IjoiNDQzIiwiaWQiOiIxMjNlNDU2Ny1lODliLTEyZDMtYTQ1Ni00MjY2MTQxNzQwMDAifQ=="));

        Assert.Equal("5.6.7.8", config.Host);
        Assert.Equal(443, config.Port);
        Assert.Equal(0, config.AlterId);
        Assert.Equal("tcp", config.Network);
        Assert.Equal("auto", config.Security);
        Assert.Equal("5.6.7.8", config.Name);
    }

    [Fact]
    public void Parses_vmess_numeric_fields()
    {
        var config = Assert.IsType<VmessConfig>(ServerLinkParser.Parse(
            "vmess://eyJ2IjoiMiIsInBzIjoibnVtIiwiYWRkIjoiOS45LjkuOSIsInBvcnQiOjg0NDMsImlkIjoiMTIzZTQ1NjctZTg5Yi0xMmQzLWE0NTYtNDI2NjE0MTc0MDAwIiwiYWlkIjoyLCJuZXQiOiJ0Y3AiLCJ0eXBlIjoibm9uZSIsInNjeSI6ImFlcy0xMjgtZ2NtIn0="));

        Assert.Equal(8443, config.Port);
        Assert.Equal(2, config.AlterId);
        Assert.Equal("aes-128-gcm", config.Security);
    }

    [Fact]
    public void Rejects_vless_and_trojan_with_out_of_range_ports()
    {
        Assert.Null(ServerLinkParser.Parse(
            "vless://123e4567-e89b-12d3-a456-426614174000@1.2.3.4:0?security=tls#Zero"));
        Assert.Null(ServerLinkParser.Parse(
            "vless://123e4567-e89b-12d3-a456-426614174000@1.2.3.4:70000?security=tls#Big"));
        Assert.Null(ServerLinkParser.Parse("trojan://pw@1.2.3.4:0#ZeroT"));
        Assert.Null(ServerLinkParser.Parse("trojan://pw@1.2.3.4:70000#BigT"));
    }

    [Fact]
    public void Rejects_malformed_links()
    {
        Assert.Null(ServerLinkParser.Parse("vmess://eyJ2IjoiMiIsInBvcnQiOiI0NDMiLCJpZCI6Im5vdC1hLXV1aWQifQ=="));
        Assert.Null(ServerLinkParser.Parse("vmess://!!!not-base64!!!"));
        Assert.Null(ServerLinkParser.Parse("ss://!!!not-base64!!!"));
        Assert.Null(ServerLinkParser.Parse("http://example.com"));
        Assert.Null(ServerLinkParser.Parse(string.Empty));
        Assert.Null(ServerLinkParser.Parse(null));
    }
}
