using SettVpn.Application.Status;
using SettVpn.Domain.Servers;
using SettVpn.Infrastructure.Configuration;
using SettVpn.Infrastructure.Networking;
using SettVpn.Infrastructure.Windows.Proxy;
using SettVpn.Infrastructure.Windows.Tun;
using SettVpn.Infrastructure.Xray;
using SettVpn.Xray;

namespace SettVpn.Infrastructure.Connection;

public sealed record ConnectionOptions
{
    public int SocksPort { get; init; } = 10808;
    public int HttpPort { get; init; } = 10809;
    public int ApiPort { get; init; } = 10085;
    public bool EnableSystemProxy { get; init; } = true;
    public int StabilityChecks { get; init; } = 3;
}

public sealed record ConnectionResult(
    bool Connected,
    string? ServerName,
    string? ExitIp,
    string? Error,
    int LatencyMs = 0);

/// <summary>
/// Proxy-mode connection lifecycle: start xray, wait for the tunnel, run stability
/// checks, measure latency, optionally enable the system proxy, stop on disconnect.
/// TUN is a separate elevated path and is not part of this service yet.
/// </summary>
public sealed class ConnectionService : IDisposable
{
    private static readonly TimeSpan ReadinessTimeout = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromMilliseconds(2500);
    private static readonly TimeSpan LatencyTimeout = TimeSpan.FromMilliseconds(4000);
    private static readonly TimeSpan ExitIpTimeout = TimeSpan.FromSeconds(5);

    private readonly XrayProcessManager _manager;
    private readonly TunnelProbe _tunnel;
    private readonly TunnelLatencyProbe _latency;
    private readonly ExitIpProbe _exitIp;
    private readonly SystemProxy _proxy;
    private readonly StatusReporter _status;
    private readonly XrayOptions _options;
    private readonly int _stabilityChecks;
    private readonly bool _enableSystemProxy;
    private readonly Func<bool> _tunProbe;
    private readonly Windows.Firewall.KillSwitchService? _killSwitch;
    private readonly TunSupervisor _tunSupervisor = new();
    private bool _viaTun;

    public ConnectionService(
        XrayProcessManager manager,
        SystemProxy proxy,
        StatusReporter status,
        ConnectionOptions? options = null,
        TunnelProbe? tunnel = null,
        TunnelLatencyProbe? latency = null,
        ExitIpProbe? exitIp = null,
        Func<bool>? tunProbe = null,
        Windows.Firewall.KillSwitchService? killSwitch = null)
    {
        _manager = manager;
        _proxy = proxy;
        _status = status;
        var connection = options ?? new ConnectionOptions();
        _stabilityChecks = connection.StabilityChecks;
        _enableSystemProxy = connection.EnableSystemProxy;
        _tunProbe = tunProbe ?? (() => new Windows.Tun.TunReadinessProbe().IsReady());
        _killSwitch = killSwitch;
        _options = new XrayOptions
        {
            SocksPort = connection.SocksPort,
            HttpPort = connection.HttpPort,
            ApiPort = connection.ApiPort,
        };
        _tunnel = tunnel ?? new TunnelProbe();
        _latency = latency ?? new TunnelLatencyProbe();
        _exitIp = exitIp ?? new ExitIpProbe();
    }

    public bool IsConnected => _viaTun ? _tunSupervisor.IsRunning : _manager.IsRunning;

    public bool SystemProxyActive => File.Exists(_proxy.BackupFile);

    public bool KillSwitchActive => _killSwitch?.IsActive ?? false;

    public Task<bool> EnableSystemProxyAsync(CancellationToken cancellationToken = default) =>
        _proxy.EnableAsync(_options.HttpPort, cancellationToken);

    public bool DisableSystemProxy() => _proxy.Disable();

    public async Task<ConnectionResult> ConnectAsync(
        ServerConfig config,
        bool tun = false,
        bool useKillSwitch = false,
        CancellationToken cancellationToken = default)
    {
        Disconnect();
        XrayStateStore.CleanupOrphans();

        var conflict = await CheckPortsAsync(cancellationToken).ConfigureAwait(false);
        if (conflict is not null)
        {
            return Fail(conflict);
        }

        var start = tun
            ? _tunSupervisor.Start(config, BuildOptions(true), useKillSwitch)
            : _manager.Start(config, BuildOptions(false));
        if (!start.Success)
        {
            return Fail(start.Error ?? "failed to start v2ray");
        }

        if (!tun && _manager.ProcessId is { } proxyPid)
        {
            XrayStateStore.Save(proxyPid);
        }

        _viaTun = tun;

        try
        {
            if (!await WaitReadyAsync(cancellationToken).ConfigureAwait(false))
            {
                return Fail("Tunnel check failed" + FailSuffix());
            }

            if (tun && !await WaitForTunAsync(cancellationToken).ConfigureAwait(false))
            {
                return Fail("TUN failed - traffic leaking" + FailSuffix());
            }

            if (tun)
            {
                _tunSupervisor.MarkReady();

                if (useKillSwitch)
                {
                    var result = _tunSupervisor.WaitForKillSwitch(TimeSpan.FromSeconds(12));
                    if (result == "ok")
                    {
                        _status.Report("Kill switch active: traffic outside the tunnel is blocked", StatusLevel.Ok);
                    }
                    else
                    {
                        _status.Report(
                            result == "timeout"
                                ? "Kill switch NOT applied (timeout) - see supervisor.log"
                                : "Kill switch NOT applied - see supervisor.log",
                            StatusLevel.Error);
                    }
                }
            }

            for (var i = 0; i < Math.Max(1, _stabilityChecks); i++)
            {
                await Task.Delay(1000, cancellationToken).ConfigureAwait(false);

                if (!IsConnected)
                {
                    return Fail("v2ray process exited" + FailSuffix());
                }

                if (!await _tunnel.IsAliveAsync(_options.SocksPort, 1, ProbeTimeout, cancellationToken)
                        .ConfigureAwait(false))
                {
                    return Fail("Server unstable (dropped)" + FailSuffix());
                }
            }

            var latency = await _latency.MeasureAsync(_options.SocksPort, LatencyTimeout, cancellationToken)
                .ConfigureAwait(false);
            if (latency >= 9999)
            {
                return Fail("Latency probe failed" + FailSuffix());
            }

            var exitIp = await _exitIp.GetAsync(_options.HttpPort, ExitIpTimeout, cancellationToken)
                .ConfigureAwait(false);

            if (_enableSystemProxy && !tun)
            {
                await _proxy.EnableAsync(_options.HttpPort, cancellationToken).ConfigureAwait(false);
            }

            _status.Report($"Connected to VPN: {config.Name}", StatusLevel.Ok);
            return new ConnectionResult(true, config.Name, exitIp, null, latency);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Disconnect();
            throw;
        }
        catch (Exception ex)
        {
            return Fail(ex.Message);
        }
    }

    public void Disconnect()
    {
        try
        {
            _proxy.Disable();
        }
        catch (Exception)
        {
            // Proxy restoration must not block stopping xray.
        }

        try
        {
            _killSwitch?.Restore();
        }
        catch (Exception)
        {
            // Firewall restore is idempotent and also runs on the next start.
        }

        if (_viaTun)
        {
            _tunSupervisor.Stop();
            _viaTun = false;
        }
        else
        {
            _manager.Stop();
            XrayStateStore.Clear();
        }
    }

    private async Task<string?> CheckPortsAsync(CancellationToken cancellationToken)
    {
        foreach (var port in new[] { _options.SocksPort, _options.HttpPort, _options.ApiPort })
        {
            if (await PortProbe.IsOpenAsync(port, TimeSpan.FromMilliseconds(400), cancellationToken)
                    .ConfigureAwait(false))
            {
                return $"Port {port} already in use - close the other VPN/xray instance";
            }
        }

        return null;
    }

    public void Dispose()
    {
        Disconnect();
        _manager.Dispose();
        _tunSupervisor.Dispose();
    }

    private string FailSuffix() =>
        _viaTun ? _tunSupervisor.FailureTail() : XrayLogReader.FailReasonSuffix(_manager.LogPath);

    private async Task<bool> WaitReadyAsync(CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + ReadinessTimeout;

        while (DateTime.UtcNow < deadline)
        {
            if (!IsConnected)
            {
                return false;
            }

            if (await _tunnel.IsAliveAsync(_options.SocksPort, 1, ProbeTimeout, cancellationToken)
                    .ConfigureAwait(false))
            {
                return true;
            }

            await Task.Delay(500, cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    private ConnectionResult Fail(string error)
    {
        _status.Report(error, StatusLevel.Warn);
        Disconnect();
        return new ConnectionResult(false, null, null, error);
    }

    private XrayOptions BuildOptions(bool tun) => _options with
    {
        Tun = tun,
        SplitDirectLines = tun ? ReadSplitLines() : [],
    };

    private static IReadOnlyList<string> ReadSplitLines()
    {
        try
        {
            var path = Configuration.AppPaths.SplitDirectFile;
            return File.Exists(path)
                ? File.ReadAllLines(path).Where(line => !string.IsNullOrWhiteSpace(line)).ToArray()
                : [];
        }
        catch (Exception)
        {
            return [];
        }
    }

    private async Task<bool> WaitForTunAsync(CancellationToken cancellationToken)
    {
        for (var i = 0; i < 4; i++)
        {
            if (_tunProbe())
            {
                return true;
            }

            await Task.Delay(1000, cancellationToken).ConfigureAwait(false);
        }

        return false;
    }
}


