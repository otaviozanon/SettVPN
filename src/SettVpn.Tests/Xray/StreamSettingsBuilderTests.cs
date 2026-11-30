using System.Text.Json.Nodes;
using SettVpn.Protocols.Parameters;
using SettVpn.Xray;

namespace SettVpn.Tests.Xray;

public sealed class StreamSettingsBuilderTests
{
    [Fact]
    public void Defaults_to_tcp_without_security()
    {
        var stream = StreamSettingsBuilder.Build(TransportParameters.Parse(string.Empty));

        Assert.Equal("tcp", stream["network"]!.GetValue<string>());
        Assert.Equal("none", stream["security"]!.GetValue<string>());
    }

    [Fact]
    public void Builds_tls_settings()
    {
        var stream = StreamSettingsBuilder.Build(TransportParameters.Parse(
            "security=tls&sni=example.com&alpn=h2,http/1.1&fp=chrome"));

        var tls = stream["tlsSettings"]!.AsObject();
        Assert.Equal("example.com", tls["serverName"]!.GetValue<string>());
        Assert.Equal("chrome", tls["fingerprint"]!.GetValue<string>());
        Assert.Equal(2, tls["alpn"]!.AsArray().Count);
    }

    [Fact]
    public void Uses_host_as_tls_sni_fallback()
    {
        var stream = StreamSettingsBuilder.Build(TransportParameters.Parse("security=tls&host=fallback.example.com"));

        Assert.Equal("fallback.example.com", stream["tlsSettings"]!["serverName"]!.GetValue<string>());
    }

    [Fact]
    public void Builds_reality_settings()
    {
        var stream = StreamSettingsBuilder.Build(TransportParameters.Parse(
            "security=reality&sni=x&pbk=y&sid=z&fp=chrome&spx=/"));

        var reality = stream["realitySettings"]!.AsObject();
        Assert.Equal("y", reality["publicKey"]!.GetValue<string>());
        Assert.Equal("z", reality["shortId"]!.GetValue<string>());
        Assert.Equal("/", reality["spiderX"]!.GetValue<string>());
    }

    [Fact]
    public void Builds_websocket_settings()
    {
        var stream = StreamSettingsBuilder.Build(TransportParameters.Parse("type=ws&path=/x&host=h"));

        var webSocket = stream["wsSettings"]!.AsObject();
        Assert.Equal("/x", webSocket["path"]!.GetValue<string>());
        Assert.Equal("h", webSocket["headers"]!["Host"]!.GetValue<string>());
    }

    [Fact]
    public void Builds_tcp_http_header_settings()
    {
        var stream = StreamSettingsBuilder.Build(TransportParameters.Parse("type=tcp&headerType=http&path=/x&host=h"));

        var header = stream["tcpSettings"]!["header"]!;
        Assert.Equal("http", header["type"]!.GetValue<string>());
        Assert.Equal("/x", header["request"]!["path"]![0]!.GetValue<string>());
        Assert.Equal("h", header["request"]!["headers"]!["Host"]![0]!.GetValue<string>());
    }

    [Fact]
    public void Keeps_grpc_and_xhttp_sections_even_when_empty()
    {
        var grpc = StreamSettingsBuilder.Build(TransportParameters.Parse("type=grpc"));
        Assert.True(grpc["grpcSettings"] is JsonObject);

        var xhttp = StreamSettingsBuilder.Build(TransportParameters.Parse("type=xhttp"));
        Assert.True(xhttp["xhttpSettings"] is JsonObject);
    }
}
