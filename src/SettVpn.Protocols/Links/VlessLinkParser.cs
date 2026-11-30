using System.Globalization;
using System.Text.RegularExpressions;
using SettVpn.Domain.Servers;

namespace SettVpn.Protocols.Links;

public static class VlessLinkParser
{
    private static readonly Regex Link = new(
        @"^vless://([^@]+)@(\[[0-9A-Fa-f:.]+\]|[^:/?#]+):(\d+)(?:\?(.*?))?(?:#(.*))?$",
        RegexOptions.CultureInvariant);

    public static VlessConfig? Parse(string uri)
    {
        var match = Link.Match(uri);
        if (!match.Success)
        {
            return null;
        }

        var uuid = match.Groups[1].Value;
        if (!Guid.TryParse(uuid, out _))
        {
            return null;
        }

        if (!int.TryParse(match.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var port)
            || port is <= 0 or > 65535)
        {
            return null;
        }

        var host = Text.HostSyntax.Unwrap(match.Groups[2].Value);
        var parameters = match.Groups[4].Value;
        var name = match.Groups[5].Value.Length > 0 ? Text.UrlText.Unescape(match.Groups[5].Value) : host;

        return new VlessConfig
        {
            Uuid = uuid,
            Host = host,
            Port = port,
            Parameters = parameters,
            Name = name,
            RawUri = uri,
        };
    }
}
