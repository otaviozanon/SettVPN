using System.Globalization;
using System.Text.Json;

namespace SettVpn.Infrastructure.Xray;

public sealed record TrafficSnapshot(long Up, long Down);

/// <summary>Port of the parsing half of Get-TrafficStats (`v2ray api statsquery` JSON).</summary>
public static class TrafficStatsParser
{
    public static TrafficSnapshot? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("stat", out var stats)
                || stats.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            long up = 0;
            long down = 0;

            foreach (var item in stats.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object
                    || !item.TryGetProperty("name", out var nameNode)
                    || nameNode.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var name = nameNode.GetString() ?? string.Empty;
                if (name.StartsWith("inbound>>>api>>>", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!item.TryGetProperty("value", out var valueNode)
                    || !TryReadInt64(valueNode, out var value)
                    || value == 0)
                {
                    continue;
                }

                if (name.EndsWith(">>>traffic>>>uplink", StringComparison.OrdinalIgnoreCase))
                {
                    up += value;
                }
                else if (name.EndsWith(">>>traffic>>>downlink", StringComparison.OrdinalIgnoreCase))
                {
                    down += value;
                }
            }

            return new TrafficSnapshot(up, down);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool TryReadInt64(JsonElement node, out long value)
    {
        if (node.ValueKind == JsonValueKind.Number)
        {
            return node.TryGetInt64(out value);
        }

        if (node.ValueKind == JsonValueKind.String)
        {
            return long.TryParse(node.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        value = 0;
        return false;
    }
}
