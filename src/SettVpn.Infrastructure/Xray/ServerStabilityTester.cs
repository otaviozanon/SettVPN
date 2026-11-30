using SettVpn.Application.Servers;
using SettVpn.Domain.Servers;
using SettVpn.Infrastructure.Networking;
using SettVpn.Xray;

namespace SettVpn.Infrastructure.Xray;

/// <summary>
/// Port of Test-ServerStable: isolated xray instance per server, readiness, stability
/// window, UDP check and real tunnel latency. Implements the Phase 3 scan contract.
/// </summary>
public sealed class ServerStabilityTester : IServerTester
{
    private static readonly TimeSpan ReadinessTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromMilliseconds(2500);
    private static readonly TimeSpan LatencyTimeout = TimeSpan.FromMilliseconds(4000);

    private readonly string _executablePath;
    private readonly string _workDirectory;
    private readonly TunnelProbe _tunnel;
    private readonly TunnelUdpProbe _udp;
    private readonly TunnelLatencyProbe _latency;

    public ServerStabilityTester(
        string executablePath,
        string workDirectory,
        TunnelProbe? tunnel = null,
        TunnelUdpProbe? udp = null,
        TunnelLatencyProbe? latency = null)
    {
        _executablePath = executablePath;
        _workDirectory = workDirectory;
        _tunnel = tunnel ?? new TunnelProbe();
        _udp = udp ?? new TunnelUdpProbe();
        _latency = latency ?? new TunnelLatencyProbe();
    }

    public async Task<ServerTestResult> TestAsync(
        ServerConfig config,
        int socksPort,
        int httpPort,
        TimeSpan stabilityWindow,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_workDirectory);
        var configPath = Path.Combine(_workDirectory, $"config-scan-{socksPort}.json");
        var logPath = Path.Combine(_workDirectory, $"xray-scan-{socksPort}.log");

        using var manager = new XrayProcessManager(_executablePath, configPath, logPath);
        var start = manager.Start(config, new XrayOptions
        {
            SocksPort = socksPort,
            HttpPort = httpPort,
        });

        if (!start.Success)
        {
            return new ServerTestResult(false, 0, start.Error);
        }

        try
        {
            if (!await WaitForTunnelAsync(manager, socksPort, cancellationToken).ConfigureAwait(false))
            {
                return Fail("Tunnel check failed", logPath);
            }

            var checks = Math.Max(1, (int)(stabilityWindow.TotalSeconds / 2));
            for (var i = 0; i < checks; i++)
            {
                await Task.Delay(1000, cancellationToken).ConfigureAwait(false);

                if (!manager.IsRunning)
                {
                    return Fail("v2ray process exited", logPath);
                }

                if (!await _tunnel.IsAliveAsync(socksPort, 1, ProbeTimeout, cancellationToken).ConfigureAwait(false))
                {
                    return Fail("Server unstable (dropped)", logPath);
                }
            }

            if (!await _udp.IsAliveAsync(socksPort, ProbeTimeout, cancellationToken).ConfigureAwait(false))
            {
                return Fail("UDP check failed", logPath);
            }

            var latency = await _latency.MeasureAsync(socksPort, LatencyTimeout, cancellationToken)
                .ConfigureAwait(false);

            return latency < 9999
                ? new ServerTestResult(true, latency, null)
                : new ServerTestResult(false, 9999, "Latency probe failed" + XrayLogReader.FailReasonSuffix(logPath));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new ServerTestResult(false, 0, ex.Message);
        }
        finally
        {
            manager.Stop();
            TryDelete(configPath);
            TryDelete(logPath);
        }
    }

    private async Task<bool> WaitForTunnelAsync(
        XrayProcessManager manager,
        int socksPort,
        CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + ReadinessTimeout;
        while (DateTime.UtcNow < deadline)
        {
            if (!manager.IsRunning)
            {
                return false;
            }

            if (await _tunnel.IsAliveAsync(socksPort, 1, ProbeTimeout, cancellationToken).ConfigureAwait(false))
            {
                return true;
            }

            await Task.Delay(500, cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    private static ServerTestResult Fail(string prefix, string logPath) =>
        new(false, 0, prefix + XrayLogReader.FailReasonSuffix(logPath));

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception)
        {
            // Leftover temp files are harmless.
        }
    }
}
