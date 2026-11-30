using SettVpn.Infrastructure.Xray;

namespace SettVpn.Tests.Xray;

public sealed class TrafficStatsClientTests
{
    [Fact]
    public async Task Returns_null_when_the_executable_is_missing()
    {
        var client = new TrafficStatsClient(Path.Combine(Path.GetTempPath(), $"nope-{Guid.NewGuid():N}.exe"));

        Assert.Null(await client.QueryAsync(10099, TimeSpan.FromMilliseconds(500)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Returns_null_for_invalid_api_port(int apiPort)
    {
        var client = new TrafficStatsClient("v2ray.exe");

        Assert.Null(await client.QueryAsync(apiPort, TimeSpan.FromMilliseconds(500)));
    }
}
