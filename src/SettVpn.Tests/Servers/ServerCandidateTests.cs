using SettVpn.Application.Servers;
using SettVpn.Domain.Servers;

namespace SettVpn.Tests.Servers;

public sealed class ServerCandidateTests
{
    private static ServerCandidate Candidate() => new(new VlessConfig
    {
        Host = "example.test",
        Port = 443,
        Name = "test",
        RawUri = "vless://test",
        Uuid = "00000000-0000-0000-0000-000000000000",
    });

    [Fact]
    public void EffectivePingPrefersMeasuredTunnelLatency()
    {
        var candidate = Candidate();
        candidate.PingMs = 2;
        candidate.RealPingMs = 310;

        Assert.Equal(310, candidate.EffectivePingMs);
    }

    [Fact]
    public void EffectivePingFallsBackToTcpWhenTunnelLatencyUnknown()
    {
        var candidate = Candidate();
        candidate.PingMs = 2;

        Assert.Equal(2, candidate.EffectivePingMs);
    }
}
