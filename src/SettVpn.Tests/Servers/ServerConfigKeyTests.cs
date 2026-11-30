using SettVpn.Domain.Servers;

namespace SettVpn.Tests.Servers;

public sealed class ServerConfigKeyTests
{
    [Fact]
    public void Key_changes_when_uuid_changes()
    {
        var first = NewVless("123e4567-e89b-12d3-a456-426614174000");
        var second = NewVless("123e4567-e89b-12d3-a456-426614174001");

        Assert.NotEqual(first.ConfigKey, second.ConfigKey);
    }

    [Fact]
    public void Key_uses_powershell_field_order()
    {
        var config = NewVless("123e4567-e89b-12d3-a456-426614174000") with { Parameters = "type=ws" };

        Assert.Equal(
            "vless|host.example|443|123e4567-e89b-12d3-a456-426614174000||||type=ws||||",
            config.ConfigKey);
    }

    [Fact]
    public void Shadowsocks_key_starts_with_protocol_and_has_no_uuid()
    {
        var config = new ShadowsocksConfig
        {
            Host = "h.example",
            Port = 8388,
            Method = "aes-256-gcm",
            Password = "secret",
            Name = "node",
            RawUri = "ss://x",
        };

        Assert.Equal("shadowsocks|h.example|8388||secret|aes-256-gcm||||||", config.ConfigKey);
    }

    [Fact]
    public void Vmess_key_includes_transport_and_tls_fields()
    {
        var config = new VmessConfig
        {
            Host = "h.example",
            Port = 443,
            Uuid = "123e4567-e89b-12d3-a456-426614174000",
            Network = "ws",
            Tls = "tls",
            Sni = "cdn.example.com",
            WebSocketHost = "cdn.example.com",
            WebSocketPath = "/p",
            Name = "vmess",
            RawUri = "vmess://x",
        };

        Assert.Equal(
            "vmess|h.example|443|123e4567-e89b-12d3-a456-426614174000|||ws||/p|cdn.example.com|tls|cdn.example.com",
            config.ConfigKey);
    }

    private static VlessConfig NewVless(string uuid) => new()
    {
        Uuid = uuid,
        Host = "host.example",
        Port = 443,
        Name = "node",
        RawUri = "vless://x",
    };
}
