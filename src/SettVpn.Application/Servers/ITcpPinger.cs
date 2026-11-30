namespace SettVpn.Application.Servers;

public interface ITcpPinger
{
    /// <summary>Connect latency in ms, or 9999 when unreachable.</summary>
    Task<int> PingAsync(string host, int port, TimeSpan timeout, CancellationToken cancellationToken);
}
