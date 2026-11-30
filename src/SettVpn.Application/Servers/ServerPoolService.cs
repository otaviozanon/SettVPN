using SettVpn.Domain.Servers;

namespace SettVpn.Application.Servers;

/// <summary>
/// Port of Get-ServerPool: drop recently failed endpoints, ping, optionally scan for
/// stable servers, then resolve countries.
/// </summary>
public sealed class ServerPoolService
{
    private readonly PingCoordinator _ping;
    private readonly ServerScanService _scan;
    private readonly CountryResolver _countries;
    private readonly TimeProvider _time;

    public ServerPoolService(
        PingCoordinator ping,
        ServerScanService scan,
        CountryResolver countries,
        TimeProvider? time = null)
    {
        _ping = ping;
        _scan = scan;
        _countries = countries;
        _time = time ?? TimeProvider.System;
    }

    public async Task<IReadOnlyList<ServerCandidate>> LoadAsync(
        IReadOnlyList<ServerConfig> configs,
        bool onlyStable,
        IReadOnlyDictionary<string, DateTimeOffset>? badServers,
        ScanOptions scanOptions,
        string language,
        CancellationToken cancellationToken = default)
    {
        var candidates = configs
            .Where(config => !IsRecentlyBad(config, badServers))
            .ToList();

        var reachable = await _ping.PingAllAsync(candidates, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (reachable.Count == 0)
        {
            return [];
        }

        var pingByKey = reachable.ToDictionary(
            candidate => candidate.Config.ConfigKey,
            candidate => candidate.PingMs,
            StringComparer.OrdinalIgnoreCase);

        IReadOnlyList<ServerCandidate> result = reachable;
        if (onlyStable)
        {
            result = await _scan.ScanAsync(
                reachable.Select(candidate => candidate.Config).ToList(),
                scanOptions,
                cancellationToken: cancellationToken).ConfigureAwait(false);

            foreach (var candidate in result)
            {
                if (pingByKey.TryGetValue(candidate.Config.ConfigKey, out var ping))
                {
                    candidate.PingMs = ping;
                }
            }
        }

        await _countries.ResolveAsync(result, language, cancellationToken).ConfigureAwait(false);
        return result;
    }

    private bool IsRecentlyBad(ServerConfig config, IReadOnlyDictionary<string, DateTimeOffset>? badServers)
    {
        if (badServers is null || badServers.Count == 0)
        {
            return false;
        }

        var key = $"{config.Host}:{config.Port}";
        foreach (var entry in badServers)
        {
            if (string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return (_time.GetUtcNow() - entry.Value).TotalMinutes < 5;
            }
        }

        return false;
    }
}
