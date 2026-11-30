using SettVpn.Domain.Servers;

namespace SettVpn.Application.Servers;

public sealed record ServerTestResult(bool Stable, int RealPingMs, string? FailReason);

/// <summary>
/// Tests one server end-to-end (start xray on the given ports, TCP+UDP, latency).
/// The real implementation lands in Phase 4; the scan service only knows this contract.
/// </summary>
public interface IServerTester
{
    Task<ServerTestResult> TestAsync(
        ServerConfig config,
        int socksPort,
        int httpPort,
        TimeSpan stabilityWindow,
        CancellationToken cancellationToken);
}
