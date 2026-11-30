using System.Globalization;
using System.Text.RegularExpressions;

namespace SettVpn.Protocols.Text;

public readonly record struct HostEndpoint(string Host, int Port);

public static class HostEndpointParser
{
    private static readonly Regex BracketedEndpoint = new(@"^\[([^\]]+)\]:(\d+)$", RegexOptions.CultureInvariant);
    private static readonly Regex PlainEndpoint = new(@"^(.+):(\d+)$", RegexOptions.CultureInvariant);

    /// <summary>Port of Split-HostPort. Rejects ports that do not fit an int.</summary>
    public static bool TryParse(string endpoint, out HostEndpoint result)
    {
        var match = BracketedEndpoint.Match(endpoint);
        if (!match.Success)
        {
            match = PlainEndpoint.Match(endpoint);
        }

        if (!match.Success)
        {
            result = default;
            return false;
        }

        if (!int.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var port))
        {
            result = default;
            return false;
        }

        result = new HostEndpoint(match.Groups[1].Value, port);
        return true;
    }
}
