using SettVpn.Application.Servers;
using SettVpn.Application.Status;
using SettVpn.Domain.Servers;

namespace SettVpn.Tests.Servers;

public sealed class ServerPoolServiceTests
{
    [Fact]
    public async Task Drops_recently_bad_servers_before_pinging()
    {
        var pinger = new FakePinger(new Dictionary<string, int> { ["a"] = 10, ["b"] = 20, ["bad"] = 5 });
        var service = Build(pinger, new FakeTester(_ => new ServerTestResult(true, 50, null)));

        var result = await service.LoadAsync(
            [Config("a"), Config("b"), Config("bad", "9.9.9.9")],
            onlyStable: false,
            new Dictionary<string, DateTimeOffset> { ["9.9.9.9:443"] = DateTimeOffset.UtcNow },
            new ScanOptions(),
            "en");

        Assert.Equal(new[] { "a", "b" }, result.Select(candidate => candidate.Config.Host));
        Assert.DoesNotContain("bad", pinger.Pinged);
    }

    [Fact]
    public async Task Keeps_bad_servers_older_than_five_minutes()
    {
        var pinger = new FakePinger(new Dictionary<string, int> { ["a"] = 10, ["9.9.9.9"] = 5 });
        var service = Build(pinger, new FakeTester(_ => new ServerTestResult(true, 50, null)));

        var result = await service.LoadAsync(
            [Config("a"), Config("bad", "9.9.9.9")],
            onlyStable: false,
            new Dictionary<string, DateTimeOffset> { ["9.9.9.9:443"] = DateTimeOffset.UtcNow.AddMinutes(-10) },
            new ScanOptions(),
            "en");

        Assert.Equal(2, result.Count);
        Assert.Contains("9.9.9.9", pinger.Pinged);
    }

    [Fact]
    public async Task Scans_when_only_stable_is_requested_and_preserves_ping()
    {
        var pinger = new FakePinger(new Dictionary<string, int> { ["1.2.3.4"] = 11, ["5.6.7.8"] = 22 });
        var tester = new FakeTester(_ => new ServerTestResult(true, 100, null));
        var service = Build(pinger, tester);

        var result = await service.LoadAsync(
            [Config("a", "1.2.3.4"), Config("b", "5.6.7.8")],
            onlyStable: true,
            badServers: null,
            new ScanOptions { MaxToTest = 10, MinStable = 0, Concurrency = 2 },
            "en");

        Assert.Equal(2, result.Count);
        Assert.All(result, candidate => Assert.Equal(100, candidate.RealPingMs));
        Assert.Equal(new[] { 11, 22 }, result.Select(candidate => candidate.PingMs).OrderBy(ping => ping));
        Assert.Equal(2, tester.Calls);
    }

    [Fact]
    public async Task Resolves_country_after_ping()
    {
        var pinger = new FakePinger(new Dictionary<string, int> { ["1.2.3.4"] = 10 });
        var service = Build(pinger, new FakeTester(_ => new ServerTestResult(false, 0, null)));

        var result = await service.LoadAsync(
            [Config("a", "1.2.3.4")],
            onlyStable: false,
            badServers: null,
            new ScanOptions(),
            "pt");

        Assert.Equal("BR", result[0].CountryCode);
        Assert.Equal("Brasil", result[0].Country);
    }

    private static ServerPoolService Build(ITcpPinger pinger, IServerTester tester)
    {
        var status = new StatusReporter();
        var ping = new PingCoordinator(pinger, status);
        var scan = new ServerScanService(tester, status);
        var countries = new CountryResolver(
            new EmptyDns(),
            _ => "BR",
            new EmptyIpCountry());

        return new ServerPoolService(ping, scan, countries);
    }

    private static VlessConfig Config(string host, string? address = null) => new()
    {
        Uuid = "123e4567-e89b-12d3-a456-426614174000",
        Host = address ?? host,
        Port = 443,
        Name = host,
        RawUri = "vless://x",
    };

    private sealed class FakePinger(Dictionary<string, int> pings) : ITcpPinger
    {
        public List<string> Pinged { get; } = [];

        public Task<int> PingAsync(string host, int port, TimeSpan timeout, CancellationToken cancellationToken)
        {
            Pinged.Add(host);
            return Task.FromResult(pings.GetValueOrDefault(host, 9999));
        }
    }

    private sealed class FakeTester(Func<ServerConfig, ServerTestResult> result) : IServerTester
    {
        public int Calls { get; private set; }

        public async Task<ServerTestResult> TestAsync(
            ServerConfig config,
            int socksPort,
            int httpPort,
            TimeSpan stabilityWindow,
            CancellationToken cancellationToken)
        {
            Calls++;
            await Task.Delay(5, cancellationToken);
            return result(config);
        }
    }

    private sealed class EmptyDns : IHostAddressResolver
    {
        public Task<IReadOnlyDictionary<string, string>> ResolveAsync(
            IReadOnlyList<string> hosts,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());
    }

    private sealed class EmptyIpCountry : IIpCountryClient
    {
        public Task<IReadOnlyDictionary<string, string>> GetCountryCodesAsync(
            IReadOnlyList<string> ipAddresses,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());
    }
}


