using SettVpn.Application.Servers;
using SettVpn.Domain.Servers;

namespace SettVpn.Tests.Servers;

public sealed class CountryResolverTests
{
    [Fact]
    public async Task Resolves_name_offline_cloudflare_online_and_fallback()
    {
        var dns = new FakeDns(new Dictionary<string, string> { ["node.example"] = "5.5.5.5" });
        var online = new FakeIpCountry(new Dictionary<string, string> { ["5.5.5.5"] = "FR" });
        var resolver = new CountryResolver(
            dns,
            ip => ip == "1.2.3.5" ? "DE" : string.Empty,
            online);

        var byName = Candidate("US-1", "1.2.3.4");
        var offline = Candidate("x", "1.2.3.5");
        var cloudflare = Candidate("cf", "104.16.0.1");
        var onlineLookup = Candidate("y", "node.example");
        var unresolved = Candidate("unknown", "unknown.example");

        await resolver.ResolveAsync([byName, offline, cloudflare, onlineLookup, unresolved], "pt");

        Assert.Equal("US", byName.CountryCode);
        Assert.Equal("Estados Unidos", byName.Country);

        Assert.Equal("DE", offline.CountryCode);
        Assert.Equal("Alemanha", offline.Country);

        Assert.Equal("Cloudflare CDN", cloudflare.Country);
        Assert.Equal(string.Empty, cloudflare.CountryCode);

        Assert.Equal("FR", onlineLookup.CountryCode);
        Assert.Equal("Franca", onlineLookup.Country);

        Assert.Equal(string.Empty, unresolved.CountryCode);
        Assert.Equal(string.Empty, unresolved.Country);
    }

    [Fact]
    public async Task Does_not_query_online_for_known_ips()
    {
        var online = new FakeIpCountry(new Dictionary<string, string>());
        var resolver = new CountryResolver(
            new FakeDns(new Dictionary<string, string>()),
            _ => "BR",
            online);

        await resolver.ResolveAsync([Candidate("a", "1.2.3.4")], "en");

        Assert.Empty(online.LastRequest);
    }

    [Fact]
    public async Task Empty_input_does_nothing()
    {
        var online = new FakeIpCountry(new Dictionary<string, string>());
        var resolver = new CountryResolver(new FakeDns(new Dictionary<string, string>()), _ => string.Empty, online);

        await resolver.ResolveAsync([], "en");

        Assert.Empty(online.LastRequest);
    }

    private static ServerCandidate Candidate(string name, string host) => new(new VlessConfig
    {
        Uuid = "123e4567-e89b-12d3-a456-426614174000",
        Host = host,
        Port = 443,
        Name = name,
        RawUri = "vless://x",
    });

    private sealed class FakeDns(Dictionary<string, string> map) : IHostAddressResolver
    {
        public Task<IReadOnlyDictionary<string, string>> ResolveAsync(
            IReadOnlyList<string> hosts,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, string>>(
                hosts.Where(map.ContainsKey).ToDictionary(host => host, host => map[host]));
    }

    private sealed class FakeIpCountry(Dictionary<string, string> map) : IIpCountryClient
    {
        public IReadOnlyList<string> LastRequest { get; private set; } = [];

        public Task<IReadOnlyDictionary<string, string>> GetCountryCodesAsync(
            IReadOnlyList<string> ipAddresses,
            CancellationToken cancellationToken)
        {
            LastRequest = ipAddresses;
            return Task.FromResult<IReadOnlyDictionary<string, string>>(
                ipAddresses.Where(map.ContainsKey).ToDictionary(ip => ip, ip => map[ip]));
        }
    }
}
