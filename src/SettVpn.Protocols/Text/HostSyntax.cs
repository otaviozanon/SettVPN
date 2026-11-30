using System.Text.RegularExpressions;

namespace SettVpn.Protocols.Text;

public static class HostSyntax
{
    private static readonly Regex BracketedHost = new(@"^\[(.+)\]$", RegexOptions.CultureInvariant);

    /// <summary>Port of ConvertTo-HostValue: removes the brackets from IPv6 literals.</summary>
    public static string Unwrap(string value)
    {
        var match = BracketedHost.Match(value);
        return match.Success ? match.Groups[1].Value : value;
    }
}
