using System.Net;
using System.Text.Json.Nodes;

namespace SettVpn.Xray;

/// <summary>
/// Port of New-SplitRoutingRules. Xray treats conditions inside one rule as AND,
/// so domains and IPs get separate rules.
/// </summary>
public static class SplitRoutingRules
{
    private static readonly string[] LocalRanges =
    [
        "10.0.0.0/8",
        "172.16.0.0/12",
        "192.168.0.0/16",
        "169.254.0.0/16",
        "127.0.0.0/8",
        "100.64.0.0/10",
        "fc00::/7",
        "fe80::/10",
        "::1/128",
    ];

    private static readonly string[] IpPrefixes = ["geoip:", "ext:"];

    public static JsonArray Build(IReadOnlyList<string> lines, bool includeLocalRanges = true)
    {
        var domains = new List<string>();
        var ips = new List<string>();

        if (includeLocalRanges)
        {
            ips.AddRange(LocalRanges);
        }

        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (HasKnownPrefix(line))
            {
                if (IpPrefixes.Any(prefix => line.StartsWith(prefix, StringComparison.Ordinal)))
                {
                    ips.Add(line);
                }
                else
                {
                    domains.Add(line);
                }

                continue;
            }

            var slash = line.IndexOf('/');
            var address = slash >= 0 ? line[..slash] : line;
            if (IPAddress.TryParse(address, out _))
            {
                ips.Add(slash >= 0 ? line : address);
            }
            else
            {
                domains.Add(line.ToLowerInvariant());
            }
        }

        var rules = new JsonArray();
        if (domains.Count > 0)
        {
            rules.Add(new JsonObject
            {
                ["type"] = "field",
                ["domain"] = ToJsonArray(domains),
                ["outboundTag"] = "direct",
            });
        }

        if (ips.Count > 0)
        {
            rules.Add(new JsonObject
            {
                ["type"] = "field",
                ["ip"] = ToJsonArray(ips),
                ["outboundTag"] = "direct",
            });
        }

        return rules;
    }

    private static bool HasKnownPrefix(string line)
    {
        foreach (var prefix in new[] { "geoip", "ext", "geosite", "domain", "full", "regexp", "keyword" })
        {
            if (line.StartsWith(prefix + ":", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static JsonArray ToJsonArray(IEnumerable<string> values)
    {
        var array = new JsonArray();
        foreach (var value in values)
        {
            array.Add(JsonValue.Create(value));
        }

        return array;
    }
}
