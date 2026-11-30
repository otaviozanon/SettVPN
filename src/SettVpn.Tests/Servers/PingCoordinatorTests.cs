using SettVpn.Application.Servers;
using SettVpn.Application.Status;
using SettVpn.Domain.Servers;

namespace SettVpn.Tests.Servers;

public sealed class PingCoordinatorTests
{
    [Fact]
    public async Task Filters_unreachable_and_sorts_by_ping()
    {
        var pinger = new FakePinger(new Dictionary<string, int>
        {
            ["a"] = 50,
            ["b"] = 9999,
            ["c"] = 10,
        });
        var messages = new List<string>();
        var status = new StatusReporter();
        status.Published += message => messages.Add(message.Message);

        var result = await new PingCoordinator(pinger, status).PingAllAsync(
            [Config("a"), Config("b"), Config("c")],
            batchSize: 2);

        Assert.Equal(new[] { "c", "a" }, result.Select(candidate => candidate.Config.Name));
        Assert.Equal(new[] { 10, 50 }, result.Select(candidate => candidate.PingMs));
        Assert.Contains("Found 2 reachable servers", messages);
    }

    [Fact]
    public async Task Empty_input_reports_zero()
    {
        var messages = new List<string>();
        var status = new StatusReporter();
        status.Published += message => messages.Add(message.Message);

        var result = await new PingCoordinator(new FakePinger(new Dictionary<string, int>()), status).PingAllAsync([]);

        Assert.Empty(result);
        Assert.Contains("Found 0 reachable servers", messages);
    }

    private static VlessConfig Config(string host) => new()
    {
        Uuid = "123e4567-e89b-12d3-a456-426614174000",
        Host = host,
        Port = 443,
        Name = host,
        RawUri = "vless://x",
    };

    private sealed class FakePinger(Dictionary<string, int> pings) : ITcpPinger
    {
        public Task<int> PingAsync(string host, int port, TimeSpan timeout, CancellationToken cancellationToken)
        {
            return Task.FromResult(pings.GetValueOrDefault(host, 9999));
        }
    }
}

