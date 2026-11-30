using SettVpn.Application.Servers;
using SettVpn.Domain.Formatting;

namespace SettVpn.Ui.ViewModels;

public sealed class ServerRow
{
    public ServerRow(ServerCandidate candidate)
    {
        Candidate = candidate;
    }

    public ServerCandidate Candidate { get; }

    public Domain.Servers.ServerConfig Config => Candidate.Config;

    public string Name => ServerDisplayName.Shorten(Config.Name);

    public string Country => Candidate.Country;

    public string Endpoint => $"{Config.Host}:{Config.Port}";

    public int Ping => Candidate.EffectivePingMs;

    public int TcpPing => Candidate.PingMs;

    public bool HasRealPing => Candidate.RealPingMs is > 0 and < 9999;

    public string PingText => Ping >= 9999 ? "dead" : HasRealPing ? $"{Ping} ms" : "—";
}
