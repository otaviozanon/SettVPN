using System.Text.RegularExpressions;

namespace SettVpn.Domain.Formatting;

/// <summary>
/// Port of Get-ShortName: strips emoji/flags/protocol junk from free-list names
/// so the server list and logs stay readable.
/// </summary>
public static class ServerDisplayName
{
    private static readonly Regex Emoji = new(@"[\uD800-\uDFFF\uFE0F\u2600-\u27BF\u2B00-\u2BFF]", RegexOptions.CultureInvariant);
    private static readonly Regex Bracketed = new(@"\[[^\]]*\]", RegexOptions.CultureInvariant);
    private static readonly Regex ProviderSuffix = new(@"\s*@[A-Za-z0-9_.-]+$", RegexOptions.CultureInvariant);
    private static readonly Regex ProtocolPrefix = new(@"\b(vless|vmess|trojan|shadowsocks)[-_ ]", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.CultureInvariant);
    private static readonly Regex HostToken = new(@"\[([^\]]+)\]", RegexOptions.CultureInvariant);

    public static string Shorten(string? name, int maxLength = 26)
    {
        if (string.IsNullOrEmpty(name))
        {
            return string.Empty;
        }

        var stripped = Emoji.Replace(name, string.Empty);

        var clean = ProtocolPrefix.Replace(
            ProviderSuffix.Replace(
                Bracketed.Replace(stripped, string.Empty),
                string.Empty),
            string.Empty);
        clean = Whitespace.Replace(clean, " ");
        clean = clean.Trim().TrimEnd('|', '-', '_', ' ');

        if (clean.Length == 0)
        {
            var host = HostToken.Match(stripped);
            clean = host.Success ? host.Groups[1].Value : stripped.Trim();
        }

        if (clean.Length > 0)
        {
            stripped = clean;
        }

        if (stripped.Length <= maxLength)
        {
            return stripped;
        }

        var keep = Math.Max(1, maxLength - 3);
        return stripped[..keep].TrimEnd() + "...";
    }
}
