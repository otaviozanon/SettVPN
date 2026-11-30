using SettVpn.Application.Servers;

namespace SettVpn.Tests.Servers;

public sealed class SamplingTests
{
    [Fact]
    public void Keeps_everything_when_below_the_cap()
    {
        var items = Enumerable.Range(0, 10).ToArray();

        Assert.Same(items, Sampling.Fair(items, 400));
        Assert.Same(items, Sampling.Spread(items, 40));
    }

    [Fact]
    public void Spreads_picks_across_the_whole_list()
    {
        var items = Enumerable.Range(0, 100).ToArray();

        var picked = Sampling.Spread(items, 12);

        Assert.Equal(12, picked.Count);
        Assert.Equal(0, picked[0]);
        Assert.Equal(88, picked[^1]);
    }

    [Fact]
    public void Fair_picks_first_and_near_last()
    {
        var items = Enumerable.Range(0, 100).ToArray();

        var picked = Sampling.Fair(items, 10);

        Assert.Equal(10, picked.Count);
        Assert.Equal(0, picked[0]);
        Assert.Equal(90, picked[^1]);
    }

    [Fact]
    public void Handles_empty_input()
    {
        Assert.Empty(Sampling.Fair(Array.Empty<int>(), 400));
        Assert.Empty(Sampling.Spread(Array.Empty<int>(), 40));
    }
}
