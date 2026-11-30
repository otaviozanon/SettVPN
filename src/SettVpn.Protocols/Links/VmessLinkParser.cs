using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using SettVpn.Domain.Servers;

namespace SettVpn.Protocols.Links;

public static class VmessLinkParser
{
    public static VmessConfig? Parse(string uri)
    {
        const string Prefix = "vmess://";
        if (!uri.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var payload = uri[Prefix.Length..];
        var decoded = Text.Base64Text.Decode(payload);
        if (string.IsNullOrEmpty(decoded))
        {
            return null;
        }

        JsonObject? json;
        try
        {
            json = JsonNode.Parse(decoded) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }

        if (json is null)
        {
            return null;
        }

        var id = GetString(json, "id", string.Empty);
        if (!Guid.TryParse(id, out _))
        {
            return null;
        }

        var host = Text.HostSyntax.Unwrap(GetString(json, "add", string.Empty));
        if (!TryGetInt(json, "port", 0, out var port) || !TryGetInt(json, "aid", 0, out var alterId))
        {
            return null;
        }

        if (host.Length == 0 || port <= 0 || port > 65535)
        {
            return null;
        }

        return new VmessConfig
        {
            Uuid = id,
            Host = host,
            Port = port,
            AlterId = alterId,
            Network = GetString(json, "net", "tcp"),
            Type = GetString(json, "type", "none"),
            Security = GetString(json, "scy", "auto"),
            Tls = GetString(json, "tls", string.Empty),
            Sni = GetString(json, "sni", string.Empty),
            WebSocketHost = GetString(json, "host", string.Empty),
            WebSocketPath = GetString(json, "path", "/"),
            Alpn = GetString(json, "alpn", string.Empty),
            Fingerprint = GetString(json, "fp", string.Empty),
            Name = GetString(json, "ps", host),
            RawUri = uri,
        };
    }

    private static JsonNode? Get(JsonObject json, string name)
    {
        foreach (var property in json)
        {
            if (string.Equals(property.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value;
            }
        }

        return null;
    }

    private static string GetString(JsonObject json, string name, string fallback)
    {
        var node = Get(json, name);
        if (node is null)
        {
            return fallback;
        }

        return node.GetValueKind() == JsonValueKind.String
            ? node.GetValue<string>()
            : node.ToJsonString();
    }

    private static bool TryGetInt(JsonObject json, string name, int fallback, out int value)
    {
        var node = Get(json, name);
        if (node is null)
        {
            value = fallback;
            return true;
        }

        var text = node.GetValueKind() == JsonValueKind.String
            ? node.GetValue<string>()
            : node.ToJsonString();

        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}
