using SettVpn.Domain.Servers;

namespace SettVpn.Protocols.Links;

/// <summary>Port of ConvertTo-Config: dispatches a share link to its protocol parser.</summary>
public static class ServerLinkParser
{
    public static ServerConfig? Parse(string? uri)
    {
        if (string.IsNullOrEmpty(uri))
        {
            return null;
        }

        if (uri.StartsWith("vless://", StringComparison.Ordinal))
        {
            return VlessLinkParser.Parse(uri);
        }

        if (uri.StartsWith("vmess://", StringComparison.Ordinal))
        {
            return VmessLinkParser.Parse(uri);
        }

        if (uri.StartsWith("trojan://", StringComparison.Ordinal))
        {
            return TrojanLinkParser.Parse(uri);
        }

        if (uri.StartsWith("ss://", StringComparison.Ordinal))
        {
            return ShadowsocksLinkParser.Parse(uri);
        }

        return null;
    }
}
