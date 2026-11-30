using SettVpn.Application.Servers;
using SettVpn.Application.Status;
using SettVpn.Domain.Servers;

namespace SettVpn.Tests.Servers;

public sealed class ServerScanServiceTests
{
    [Fact]
    public async Task Stops_starting_when_min_stable_is_reached()
    {
        var tester = new FakeTester(_ => new ServerTestResult(true, 50, null));
        var service = new ServerScanService(tester, new StatusReporter());
        var configs = Enumerable.Range(0, 5).Select(i => Config($"n{i}")).ToArray();

        var result = await service.ScanAsync(
            configs,
            new ScanOptions { MaxToTest = 5, MinStable = 2, Concurrency = 2 });

        Assert.InRange(result.Count, 2, 4);
        Assert.InRange(tester.Calls.Count, 2, 4);
        Assert.All(result, candidate => Assert.Equal(50, candidate.RealPingMs));
    }

    [Fact]
    public async Task Tests_everything_when_min_stable_is_zero()
    {
        var tester = new FakeTester(config => new ServerTestResult(config.Port != 9, 10, null));
        var service = new ServerScanService(tester, new StatusReporter());
        var configs = new VlessConfig[]
        {
            Config("a", 443),
            Config("b", 9),
            Config("c", 443),
            Config("d", 443),
        };

        var result = await service.ScanAsync(
            configs,
            new ScanOptions { MaxToTest = 10, MinStable = 0, Concurrency = 2 });

        Assert.Equal(4, tester.Calls.Count);
        Assert.Equal(3, result.Count);
    }

    [Fact]
    public async Task Respects_concurrency_and_reuses_slot_ports()
    {
        var tester = new FakeTester(_ => new ServerTestResult(false, 0, "dead"));
        var service = new ServerScanService(tester, new StatusReporter());
        var configs = Enumerable.Range(0, 6).Select(i => Config($"n{i}")).ToArray();

        await service.ScanAsync(
            configs,
            new ScanOptions { MaxToTest = 10, MinStable = 0, Concurrency = 2, PortBase = 21000 });

        Assert.Equal(6, tester.Calls.Count);
        Assert.True(tester.MaxActive <= 2);
        Assert.All(tester.Calls, call => Assert.Contains(call.SocksPort, new[] { 21000, 21010 }));
        Assert.Contains(tester.Calls, call => call.SocksPort == 21000);
        Assert.Contains(tester.Calls, call => call.SocksPort == 21010);
    }

    [Fact]
    public async Task Sorts_stable_servers_by_real_ping()
    {
        var pings = new Dictionary<string, int>
        {
            ["a"] = 50,
            ["b"] = 10,
            ["c"] = 0,
        };
        var tester = new FakeTester(config => new ServerTestResult(true, pings[config.Name], null));
        var service = new ServerScanService(tester, new StatusReporter());

        var result = await service.ScanAsync(
            [Config("a"), Config("b"), Config("c")],
            new ScanOptions { MaxToTest = 10, MinStable = 0, Concurrency = 1 });

        Assert.Equal(new[] { "b", "a", "c" }, result.Select(candidate => candidate.Config.Name));
    }

    [Fact]
    public async Task Discards_testers_that_throw()
    {
        var tester = new FakeTester(_ => throw new InvalidOperationException("boom"));
        var service = new ServerScanService(tester, new StatusReporter());

        var result = await service.ScanAsync(
            [Config("a")],
            new ScanOptions { MaxToTest = 1, MinStable = 0, Concurrency = 1 });

        Assert.Empty(result);
    }

    [Fact]
    public async Task Reports_progress_until_completion()
    {
        var tester = new FakeTester(_ => new ServerTestResult(true, 10, null));
        var service = new ServerScanService(tester, new StatusReporter());
        var progress = new List<ScanProgress>();

        await service.ScanAsync(
            [Config("a"), Config("b")],
            new ScanOptions { MaxToTest = 10, MinStable = 0, Concurrency = 1 },
            new ListProgress(progress));

        Assert.NotEmpty(progress);
        Assert.Equal(100, progress[^1].Percent);
        Assert.Equal(2, progress[^1].Tested);
    }

    private sealed class ListProgress(List<ScanProgress> items) : IProgress<ScanProgress>
    {
        public void Report(ScanProgress value) => items.Add(value);
    }

    private static VlessConfig Config(string name, int port = 443) => new()
    {
        Uuid = "123e4567-e89b-12d3-a456-426614174000",
        Host = name,
        Port = port,
        Name = name,
        RawUri = "vless://x",
    };

    private sealed class FakeTester(Func<ServerConfig, ServerTestResult> result) : IServerTester
    {
        private readonly object _gate = new();
        private readonly List<(int SocksPort, int HttpPort)> _calls = [];
        private int _active;
        private int _maxActive;

        public int MaxActive
        {
            get
            {
                lock (_gate)
                {
                    return _maxActive;
                }
            }
        }

        public IReadOnlyList<(int SocksPort, int HttpPort)> Calls
        {
            get
            {
                lock (_gate)
                {
                    return _calls.ToArray();
                }
            }
        }

        public async Task<ServerTestResult> TestAsync(
            ServerConfig config,
            int socksPort,
            int httpPort,
            TimeSpan stabilityWindow,
            CancellationToken cancellationToken)
        {
            lock (_gate)
            {
                _active++;
                _maxActive = Math.Max(_maxActive, _active);
                _calls.Add((socksPort, httpPort));
            }

            try
            {
                await Task.Delay(20, cancellationToken);
                return result(config);
            }
            finally
            {
                lock (_gate)
                {
                    _active--;
                }
            }
        }
    }
}

