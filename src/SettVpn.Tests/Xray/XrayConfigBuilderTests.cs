using System.Text.Json.Nodes;
using SettVpn.Domain.Servers;
using SettVpn.Xray;

namespace SettVpn.Tests.Xray;

public sealed class XrayConfigBuilderTests
{
    private static readonly VlessConfig Vless = new()
    {
        Uuid = "123e4567-e89b-12d3-a456-426614174000",
        Host = "1.2.3.4",
        Port = 443,
        Name = "test",
        RawUri = "vless://x",
    };

    private static readonly XrayOptions ProxyOptions = new() { LogPath = "xray.log" };

    [Fact]
    public void Builds_proxy_inbounds_on_loopback()
    {
        var result = XrayConfigBuilder.Build(Vless, ProxyOptions);

        Assert.True(result.Success);
        var config = result.Config!;
        Assert.Equal("warning", config["log"]!["loglevel"]!.GetValue<string>());
        Assert.Equal("xray.log", config["log"]!["error"]!.GetValue<string>());

        var inbounds = config["inbounds"]!.AsArray();
        Assert.Equal(2, inbounds.Count);
        Assert.All(inbounds, inbound => Assert.Equal("127.0.0.1", inbound!["listen"]!.GetValue<string>()));
        Assert.Equal(10808, inbounds[0]!["port"]!.GetValue<int>());
        Assert.Equal(10809, inbounds[1]!["port"]!.GetValue<int>());
        Assert.Null(config["routing"]);
    }

    [Fact]
    public void Uses_default_ports_when_options_are_zero()
    {
        var result = XrayConfigBuilder.Build(Vless, ProxyOptions with { SocksPort = 0, HttpPort = 0 });
        var inbounds = result.Config!["inbounds"]!.AsArray();

        Assert.Equal(10808, inbounds[0]!["port"]!.GetValue<int>());
        Assert.Equal(10809, inbounds[1]!["port"]!.GetValue<int>());
    }

    [Fact]
    public void Adds_tun_inbound_and_direct_outbound()
    {
        var result = XrayConfigBuilder.Build(Vless, ProxyOptions with
        {
            Tun = true,
            SplitDirectLines = ["netflix.com"],
        });

        var config = result.Config!;
        var tun = config["inbounds"]!.AsArray().Single(node => node!["protocol"]!.GetValue<string>() == "tun");
        Assert.Equal(1500, tun!["settings"]!["mtu"]!.GetValue<int>());
        Assert.Equal(2, tun["settings"]!["autoSystemRoutingTable"]!.AsArray().Count);

        var outbounds = config["outbounds"]!.AsArray();
        Assert.Equal("vless", outbounds[0]!["protocol"]!.GetValue<string>());
        Assert.Equal("freedom", outbounds[1]!["protocol"]!.GetValue<string>());
        Assert.Equal("direct", outbounds[1]!["tag"]!.GetValue<string>());

        var rules = config["routing"]!["rules"]!.AsArray();
        Assert.Contains(rules, rule => rule!["domain"] is JsonArray);
    }

    [Fact]
    public void Adds_stats_api_and_rule()
    {
        var result = XrayConfigBuilder.Build(Vless, ProxyOptions with { ApiPort = 10099 });

        var config = result.Config!;
        Assert.Equal("api", config["api"]!["tag"]!.GetValue<string>());
        Assert.NotNull(config["stats"]);
        Assert.True(config["policy"]!["system"]!["statsInboundUplink"]!.GetValue<bool>());

        var apiInbound = config["inbounds"]!.AsArray()
            .Single(node => node!["protocol"]!.GetValue<string>() == "dokodemo-door");
        Assert.Equal(10099, apiInbound!["port"]!.GetValue<int>());

        var apiRule = config["routing"]!["rules"]!.AsArray()
            .Single(node => node!["outboundTag"]!.GetValue<string>() == "api");
        Assert.Equal("api", apiRule!["inboundTag"]![0]!.GetValue<string>());
    }

    [Fact]
    public void Carries_vless_flow_and_packet_encoding()
    {
        var config = Vless with
        {
            Parameters = "flow=xtls-rprx-vision&packetEncoding=xudp&encryption=none",
        };

        var result = XrayConfigBuilder.Build(config, ProxyOptions);
        var outbound = result.Config!["outbounds"]![0]!;

        Assert.Equal("xtls-rprx-vision", outbound["settings"]!["vnext"]![0]!["users"]![0]!["flow"]!.GetValue<string>());
        Assert.Equal("xudp", outbound["settings"]!["packetEncoding"]!.GetValue<string>());
        Assert.Equal("none", outbound["settings"]!["vnext"]![0]!["users"]![0]!["encryption"]!.GetValue<string>());
    }

    [Fact]
    public void Trojan_forces_tls_and_uses_host_as_sni()
    {
        var trojan = new TrojanConfig
        {
            Password = "pw",
            Host = "1.2.3.4",
            Port = 443,
            Name = "t",
            RawUri = "trojan://x",
        };

        var result = XrayConfigBuilder.Build(trojan, ProxyOptions);
        var stream = result.Config!["outbounds"]![0]!["streamSettings"]!;

        Assert.Equal("tls", stream["security"]!.GetValue<string>());
        Assert.Equal("1.2.3.4", stream["tlsSettings"]!["serverName"]!.GetValue<string>());
    }

    [Fact]
    public void Rejects_unknown_shadowsocks_method_and_non_tcp_transport()
    {
        var unknownMethod = new ShadowsocksConfig
        {
            Method = "unknown",
            Password = "p",
            Host = "1.2.3.4",
            Port = 8388,
            Name = "s",
            RawUri = "ss://x",
        };
        Assert.False(XrayConfigBuilder.Build(unknownMethod, ProxyOptions).Success);

        var webSocketTransport = unknownMethod with { Method = "aes-256-gcm", Parameters = "type=ws" };
        Assert.False(XrayConfigBuilder.Build(webSocketTransport, ProxyOptions).Success);
    }

    [Fact]
    public void Builds_vmess_websocket_with_tls()
    {
        var vmess = new VmessConfig
        {
            Uuid = "123e4567-e89b-12d3-a456-426614174000",
            Host = "1.2.3.4",
            Port = 443,
            Network = "ws",
            Tls = "tls",
            Sni = "cdn.example.com",
            WebSocketHost = "cdn.example.com",
            WebSocketPath = "/p",
            Name = "v",
            RawUri = "vmess://x",
        };

        var result = XrayConfigBuilder.Build(vmess, ProxyOptions);
        var outbound = result.Config!["outbounds"]![0]!;

        Assert.Equal("vmess", outbound["protocol"]!.GetValue<string>());
        Assert.Equal("ws", outbound["streamSettings"]!["network"]!.GetValue<string>());
        Assert.Equal("/p", outbound["streamSettings"]!["wsSettings"]!["path"]!.GetValue<string>());
        Assert.Equal("cdn.example.com", outbound["streamSettings"]!["tlsSettings"]!["serverName"]!.GetValue<string>());
    }

    [Fact]
    public void Rejects_vmess_non_tcp_ws_transport()
    {
        var vmess = new VmessConfig
        {
            Uuid = "123e4567-e89b-12d3-a456-426614174000",
            Host = "1.2.3.4",
            Port = 443,
            Network = "grpc",
            Name = "v",
            RawUri = "vmess://x",
        };

        var result = XrayConfigBuilder.Build(vmess, ProxyOptions);

        Assert.False(result.Success);
        Assert.Null(result.Config);
        Assert.Contains("grpc", result.SkipReason, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_xhttp_for_every_protocol()
    {
        var result = XrayConfigBuilder.Build(
            Vless with { Parameters = "type=xhttp" },
            ProxyOptions);

        Assert.False(result.Success);
        Assert.Contains("xhttp", result.SkipReason, StringComparison.Ordinal);
    }
}
