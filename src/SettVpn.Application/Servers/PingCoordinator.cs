using SettVpn.Application.Status;
using SettVpn.Domain.Servers;

namespace SettVpn.Application.Servers;

/// <summary>Port of Get-ConfigsWithPing: batched TCP reachability, sorted by latency.</summary>
public sealed class PingCoordinator
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    private readonly ITcpPinger _pinger;
    private readonly StatusReporter _status;

    public PingCoordinator(ITcpPinger pinger, StatusReporter status)
    {
        _pinger = pinger;
        _status = status;
    }

    public async Task<IReadOnlyList<ServerCandidate>> PingAllAsync(
        IReadOnlyList<ServerConfig> configs,
        int batchSize = 64,
        CancellationToken cancellationToken = default,
        IProgress<int>? progress = null)
    {
        _status.Report($"Testing connectivity for {configs.Count} configs...");

        var candidates = new List<ServerCandidate>(configs.Count);
        var size = Math.Max(1, batchSize);

        for (var offset = 0; offset < configs.Count; offset += size)
        {
            var batch = configs.Skip(offset).Take(size).ToArray();
            var pings = batch.Select(async config =>
            {
                var milliseconds = await _pinger.PingAsync(
                    config.Host,
                    config.Port,
                    Timeout,
                    cancellationToken).ConfigureAwait(false);

                return new ServerCandidate(config) { PingMs = milliseconds };
            });

            candidates.AddRange(await Task.WhenAll(pings).ConfigureAwait(false));
            progress?.Report((int)Math.Round(100.0 * Math.Min(configs.Count, offset + batch.Length) / Math.Max(1, configs.Count)));
        }

        var reachable = candidates
            .Where(candidate => candidate.PingMs < 9999)
            .OrderBy(candidate => candidate.PingMs)
            .ToList();

        _status.Report($"Found {reachable.Count} reachable servers", StatusLevel.Ok);
        return reachable;
    }
}
