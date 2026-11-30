using SettVpn.Application.Servers;

namespace SettVpn.Tests.Servers;

public sealed class ScanEtaTests
{
    [Theory]
    [InlineData(150, 25, 5, 600)]
    [InlineData(100, 10, 10, 0)]
    [InlineData(0, 10, 0, 0)]
    [InlineData(30, 25, 1, 720)]
    public void Estimates_remaining_seconds(double elapsed, int total, int tested, double expected)
    {
        Assert.Equal(expected, ScanEta.Estimate(elapsed, total, tested), precision: 3);
    }

    [Fact]
    public void Counts_down_from_the_deadline()
    {
        var now = new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal(100, ScanEta.RemainingSeconds(now.AddSeconds(100), now));
        Assert.Equal(0, ScanEta.RemainingSeconds(now.AddSeconds(-5), now));
    }
}
