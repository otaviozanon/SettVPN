using System.Text.RegularExpressions;
using SettVpn.Domain.Servers;

namespace SettVpn.Protocols.Links;

public static class ShadowsocksLinkParser
{
    private static readonly Regex Scheme = new(@"^ss://(.+)$", RegexOptions.CultureInvariant);
    private static readonly Regex Fragment = new(@"^(.*?)#(.*)$", RegexOptions.CultureInvariant);
    private static readonly Regex Query = new(@"^(.*?)\?(.*)$", RegexOptions.CultureInvariant);
    private static readonly Regex UserInfo = new(@"^([^@]+)@(.+)$", RegexOptions.CultureInvariant);
    private static readonly Regex Credentials = new(@"^([^:]+):(.+)$", RegexOptions.CultureInvariant);
    private static readonly Regex Legacy = new(@"^([^:]+):(.+)@(.+)$", RegexOptions.CultureInvariant);

    public static ShadowsocksConfig? Parse(string uri)
    {
        var scheme = Scheme.Match(uri);
        if (!scheme.Success)
        {
            return null;
        }

        var body = scheme.Groups[1].Value;
        var name = string.Empty;

        var fragment = Fragment.Match(body);
        if (fragment.Success)
        {
            body = fragment.Groups[1].Value;
            name = Text.UrlText.Unescape(fragment.Groups[2].Value);
        }

        var query = Query.Match(body);
        if (query.Success)
        {
            body = query.Groups[1].Value;
        }

        var method = string.Empty;
        var password = string.Empty;
        var endpoint = string.Empty;

        var userInfo = UserInfo.Match(body);
        if (userInfo.Success)
        {
            var credentials = Text.Base64Text.Decode(userInfo.Groups[1].Value);
            if (string.IsNullOrEmpty(credentials))
            {
                credentials = Text.UrlText.Unescape(userInfo.Groups[1].Value);
            }

            var match = Credentials.Match(credentials);
            if (match.Success)
            {
                method = match.Groups[1].Value;
                password = match.Groups[2].Value;
            }

            endpoint = userInfo.Groups[2].Value;
        }
        else
        {
            var decoded = Text.Base64Text.Decode(body);
            if (decoded is not null)
            {
                var match = Legacy.Match(decoded);
                if (match.Success)
                {
                    method = match.Groups[1].Value;
                    password = match.Groups[2].Value;
                    endpoint = match.Groups[3].Value;
                }
            }
        }

        if (string.IsNullOrEmpty(method) || string.IsNullOrEmpty(endpoint))
        {
            return null;
        }

        if (!Text.HostEndpointParser.TryParse(endpoint, out var hostPort))
        {
            return null;
        }

        if (hostPort.Port <= 0 || hostPort.Port > 65535)
        {
            return null;
        }

        if (name.Length == 0)
        {
            name = hostPort.Host;
        }

        return new ShadowsocksConfig
        {
            Method = method,
            Password = password,
            Host = hostPort.Host,
            Port = hostPort.Port,
            Parameters = string.Empty,
            Name = name,
            RawUri = uri,
        };
    }
}
