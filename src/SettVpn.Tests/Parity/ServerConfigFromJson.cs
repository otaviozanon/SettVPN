using System.Text.Json.Nodes;
using SettVpn.Domain.Servers;

namespace SettVpn.Tests.Parity;

/// <summary>Rebuilds a ServerConfig from the same field names the PowerShell hashtable uses.</summary>
internal static class ServerConfigFromJson
{
    public static ServerConfig From(JsonObject config)
    {
        var protocol = RequiredString(config, "Protocol");
        var host = RequiredString(config, "Host");
        var port = config["Port"]!.GetValue<int>();
        var name = RequiredString(config, "Name");
        var parameters = OptionalString(config, "Params");

        switch (protocol)
        {
            case "vless":
                return new VlessConfig
                {
                    Uuid = RequiredString(config, "UUID"),
                    Host = host,
                    Port = port,
                    Parameters = parameters,
                    Name = name,
                    RawUri = string.Empty,
                };

            case "trojan":
                return new TrojanConfig
                {
                    Password = RequiredString(config, "Password"),
                    Host = host,
                    Port = port,
                    Parameters = parameters,
                    Name = name,
                    RawUri = string.Empty,
                };

            case "shadowsocks":
                return new ShadowsocksConfig
                {
                    Method = RequiredString(config, "Method"),
                    Password = RequiredString(config, "Password"),
                    Host = host,
                    Port = port,
                    Parameters = parameters,
                    Name = name,
                    RawUri = string.Empty,
                };

            case "vmess":
                return new VmessConfig
                {
                    Uuid = RequiredString(config, "UUID"),
                    Host = host,
                    Port = port,
                    AlterId = OptionalInt(config, "AlterID"),
                    Network = OptionalString(config, "Network", "tcp"),
                    Type = OptionalString(config, "Type", "none"),
                    Security = OptionalString(config, "Security", "auto"),
                    Tls = OptionalString(config, "TLS"),
                    Sni = OptionalString(config, "SNI"),
                    WebSocketHost = OptionalString(config, "WsHost"),
                    WebSocketPath = OptionalString(config, "WsPath", "/"),
                    Alpn = OptionalString(config, "Alpn"),
                    Fingerprint = OptionalString(config, "Fingerprint"),
                    Name = name,
                    RawUri = string.Empty,
                };

            default:
                throw new InvalidOperationException($"Unknown protocol in parity case: {protocol}");
        }
    }

    public static string RequiredString(JsonObject node, string name) =>
        node[name]?.GetValue<string>() ?? throw new InvalidOperationException($"Missing '{name}'");

    private static string OptionalString(JsonObject node, string name, string fallback = "")
    {
        var value = node[name];
        return value is null ? fallback : value.GetValue<string>();
    }

    private static int OptionalInt(JsonObject node, string name, int fallback = 0)
    {
        var value = node[name];
        return value is null ? fallback : value.GetValue<int>();
    }
}
