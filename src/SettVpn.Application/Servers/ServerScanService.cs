using SettVpn.Application.Status;
using SettVpn.Domain.Formatting;
using SettVpn.Domain.Servers;

namespace SettVpn.Application.Servers;

/// <summary>
/// Port of Scan-StableServers without runspaces: a free slot picks the next server
/// as soon as it finishes, so the scan is not held hostage by the slowest timeout.
/// </summary>
public sealed class ServerScanService
{
    private readonly IServerTester _tester;
    private readonly StatusReporter _status;
    private readonly TimeProvider _time;

    public ServerScanService(IServerTester tester, StatusReporter status, TimeProvider? time = null)
    {
        _tester = tester;
        _status = status;
        _time = time ?? TimeProvider.System;
    }

    public async Task<IReadOnlyList<ServerCandidate>> ScanAsync(
        IReadOnlyList<ServerConfig> configs,
        ScanOptions options,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (configs.Count == 0)
        {
            return [];
        }

        var sample = Sampling.Spread(configs, options.MaxToTest);
        var total = sample.Count;
        if (total == 0)
        {
            return [];
        }

        var concurrency = Math.Min(options.ResolveConcurrency(), total);
        var queue = new Queue<ServerConfig>(sample);
        var freePorts = new Queue<int>(
            Enumerable.Range(0, concurrency).Select(slot => options.PortBase + (slot * 10)));
        var running = new Dictionary<Task<ServerTestResult>, RunningTest>();
        var stable = new List<ServerCandidate>();
        var started = _time.GetTimestamp();
        var tested = 0;
        var stopStarting = false;

        while (queue.Count > 0 || running.Count > 0)
        {
            while (!stopStarting && running.Count < concurrency && queue.Count > 0)
            {
                var config = queue.Dequeue();
                var socksPort = freePorts.Dequeue();
                var task = _tester.TestAsync(
                    config,
                    socksPort,
                    socksPort + 1,
                    options.StabilityWindow,
                    cancellationToken);
                running[task] = new RunningTest(config, socksPort);
            }

            if (running.Count == 0)
            {
                break;
            }

            var finished = await Task.WhenAny(running.Keys).ConfigureAwait(false);
            var entry = running[finished];
            running.Remove(finished);
            freePorts.Enqueue(entry.SocksPort);
            tested++;

            ServerTestResult result;
            try
            {
                result = await finished.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                result = new ServerTestResult(false, 0, ex.Message);
            }

            var candidate = new ServerCandidate(entry.Config);
            if (result.Stable)
            {
                candidate.RealPingMs = result.RealPingMs;
                stable.Add(candidate);
                ReportWorking(entry.Config.Name, result.RealPingMs);

                if (options.MinStable > 0 && stable.Count >= options.MinStable)
                {
                    stopStarting = true;
                    _status.Report($"Stopping scan: {stable.Count} working servers", StatusLevel.Ok);
                }
            }
            else
            {
                _status.Report($"Discarded: {ServerDisplayName.Shorten(entry.Config.Name)}", StatusLevel.Warn);
            }

            var elapsed = _time.GetElapsedTime(started).TotalSeconds;
            var eta = ScanEta.Estimate(elapsed, total, tested);
            progress?.Report(new ScanProgress(
                total,
                tested,
                stable.Count,
                (int)((double)tested / total * 100),
                eta));
        }

        return stable.OrderBy(candidate => candidate.StabilitySortPing).ToList();
    }

    private void ReportWorking(string name, int realPingMs)
    {
        var shortName = ServerDisplayName.Shorten(name);
        if (realPingMs is > 0 and < 9999)
        {
            _status.Report($"Working (TCP+UDP, {realPingMs}ms real): {shortName}", StatusLevel.Ok);
        }
        else
        {
            _status.Report($"Working (TCP+UDP): {shortName}", StatusLevel.Ok);
        }
    }

    private sealed record RunningTest(ServerConfig Config, int SocksPort);
}
