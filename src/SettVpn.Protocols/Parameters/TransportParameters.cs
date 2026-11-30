using System.Text.RegularExpressions;

namespace SettVpn.Protocols.Parameters;

/// <summary>
/// Port of ConvertTo-ParamHashtable/Get-ParamValue. PowerShell hashtables are
/// case-insensitive, so lookups are too.
/// </summary>
public static class TransportParameters
{
    private static readonly Regex Pair = new(@"^([^=]+)=(.+)$", RegexOptions.CultureInvariant);

    public static Dictionary<string, string> Parse(string? parameters)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(parameters))
        {
            return result;
        }

        foreach (var pair in parameters.Split('&'))
        {
            var match = Pair.Match(pair);
            if (!match.Success)
            {
                continue;
            }

            result[match.Groups[1].Value] = SettVpn.Protocols.Text.UrlText.Unescape(match.Groups[2].Value);
        }

        return result;
    }

    public static string Get(this IReadOnlyDictionary<string, string> parameters, string key, string fallback = "")
    {
        return parameters.TryGetValue(key, out var value) ? value : fallback;
    }
}
