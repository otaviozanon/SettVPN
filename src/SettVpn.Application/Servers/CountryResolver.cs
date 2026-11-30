using System.Net;
using SettVpn.Application.Localization;
using SettVpn.Protocols.Networking;

namespace SettVpn.Application.Servers;

/// <summary>
/// Port of Resolve-Countries. Name wins over DNS/CDN, Cloudflare is labelled as CDN,
/// offline GeoIP comes before the online batch fallback.
/// </summary>
public sealed class CountryResolver
{
    private readonly IHostAddressResolver _dns;
    private readonly Func<string, string> _offlineLookup;
    private readonly IIpCountryClient _ipCountry;

    public CountryResolver(
        IHostAddressResolver dns,
        Func<string, string> offlineLookup,
        IIpCountryClient ipCountry)
    {
        _dns = dns;
        _offlineLookup = offlineLookup;
        _ipCountry = ipCountry;
    }

    public async Task ResolveAsync(
        IReadOnlyList<ServerCandidate> candidates,
        string language,
        CancellationToken cancellationToken = default)
    {
        if (candidates.Count == 0)
        {
            return;
        }

        var nameCodes = new Dictionary<ServerCandidate, string>();
        var hosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var candidate in candidates)
        {
            var nameCode = CountryNames.GetCodeFromName(candidate.Config.Name, language);
            nameCodes[candidate] = nameCode;

            if (candidate.Config.Host.Length > 0 && !IPAddress.TryParse(candidate.Config.Host, out _))
            {
                hosts.Add(candidate.Config.Host);
            }
        }

        var hostToIp = hosts.Count > 0
            ? await _dns.ResolveAsync(hosts.ToList(), cancellationToken).ConfigureAwait(false)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new List<(ServerCandidate Candidate, string Ip)>();

        foreach (var candidate in candidates)
        {
            var ip = ResolveIp(candidate.Config.Host, hostToIp);

            if (nameCodes[candidate].Length > 0)
            {
                SetCountry(candidate, nameCodes[candidate], language);
                continue;
            }

            if (ip.Length == 0)
            {
                continue;
            }

            if (CloudflareRanges.Matches(ip))
            {
                candidate.Country = "Cloudflare CDN";
                continue;
            }

            var offline = _offlineLookup(ip);
            if (offline.Length > 0)
            {
                SetCountry(candidate, offline, language);
                continue;
            }

            pending.Add((candidate, ip));
            missing.Add(ip);
        }

        if (missing.Count > 0)
        {
            var online = await _ipCountry.GetCountryCodesAsync(missing.ToList(), cancellationToken)
                .ConfigureAwait(false);

            foreach (var (candidate, ip) in pending)
            {
                if (online.TryGetValue(ip, out var code) && code.Length > 0)
                {
                    SetCountry(candidate, code, language);
                }
            }
        }

        foreach (var candidate in candidates)
        {
            if (candidate.Country.Length == 0 && nameCodes[candidate].Length > 0)
            {
                SetCountry(candidate, nameCodes[candidate], language);
            }
        }
    }

    private static string ResolveIp(string host, IReadOnlyDictionary<string, string> hostToIp)
    {
        if (IPAddress.TryParse(host, out _))
        {
            return host;
        }

        return hostToIp.TryGetValue(host, out var ip) ? ip : string.Empty;
    }

    private static void SetCountry(ServerCandidate candidate, string code, string language)
    {
        candidate.CountryCode = code;
        candidate.Country = CountryNames.GetName(code, language);
    }
}
