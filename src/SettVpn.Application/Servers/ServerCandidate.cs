using SettVpn.Domain.Servers;

namespace SettVpn.Application.Servers;

/// <summary>Server plus the measurements collected during ping/scan.</summary>
public sealed class ServerCandidate
{
    public ServerCandidate(ServerConfig config)
    {
        Config = config;
    }

    public ServerConfig Config { get; }

    /// <summary>TCP reachability, 9999 = unreachable (same sentinel as the PS app).</summary>
    public int PingMs { get; set; } = 9999;

    /// <summary>Latency measured through the tunnel; 0 = not measured.</summary>
    public int RealPingMs { get; set; }

    /// <summary>Port of Get-ServerPingMs: prefer the real tunnel latency.</summary>
    public int EffectivePingMs => RealPingMs is > 0 and < 9999 ? RealPingMs : PingMs;

    /// <summary>Port of the Scan-StableServers sort: unknown real ping sorts last.</summary>
    public int StabilitySortPing => RealPingMs is > 0 and < 9999 ? RealPingMs : 9999;

    public string CountryCode { get; set; } = string.Empty;

    public string Country { get; set; } = string.Empty;
}
