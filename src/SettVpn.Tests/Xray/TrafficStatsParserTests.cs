using SettVpn.Infrastructure.Xray;

namespace SettVpn.Tests.Xray;

public sealed class TrafficStatsParserTests
{
    [Fact]
    public void Sums_uplink_and_downlink_and_ignores_the_api_inbound()
    {
        const string json = """
            {"stat":[
              {"name":"inbound>>>socks-in>>>traffic>>>uplink","value":"100"},
              {"name":"inbound>>>socks-in>>>traffic>>>downlink","value":200},
              {"name":"inbound>>>api>>>traffic>>>uplink","value":"999"},
              {"name":"outbound>>>direct>>>traffic>>>downlink","value":"50"},
              {"name":"other","value":"7"},
              {"name":"zero>>>traffic>>>uplink","value":"0"}
            ]}
            """;

        var snapshot = TrafficStatsParser.Parse(json);

        Assert.NotNull(snapshot);
        Assert.Equal(100, snapshot.Up);
        Assert.Equal(250, snapshot.Down);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"stat\":{}}")]
    public void Returns_null_for_invalid_or_missing_stats(string json)
    {
        Assert.Null(TrafficStatsParser.Parse(json));
    }

    [Fact]
    public void Returns_zeroes_for_an_empty_stat_array()
    {
        var snapshot = TrafficStatsParser.Parse("""{"stat":[]}""");

        Assert.NotNull(snapshot);
        Assert.Equal(0, snapshot.Up);
        Assert.Equal(0, snapshot.Down);
    }
}
