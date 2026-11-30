using System.Text.RegularExpressions;
using SettVpn.Domain.Servers;

namespace SettVpn.Protocols.Policy;

/// <summary>
/// Port of Test-ConfigStable: rejects only transports the xray build cannot run
/// (xhttp) or that proved unstable (grpc). Reality and Cloudflare IPs are allowed;
/// the real tunnel test decides later.
/// </summary>
public static class TransportSupportPolicy
{
    private static readonly Regex UnsupportedTransport = new(
        "type=(grpc|xhttp)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public static bool IsSupported(ServerConfig config)
    {
        if (config.Parameters.Length > 0 && UnsupportedTransport.IsMatch(config.Parameters))
        {
            return false;
        }

        if (config is VmessConfig vmess && vmess.Network.Length > 0)
        {
            return string.Equals(vmess.Network, "tcp", StringComparison.OrdinalIgnoreCase)
                || string.Equals(vmess.Network, "ws", StringComparison.OrdinalIgnoreCase);
        }

        return true;
    }
}
