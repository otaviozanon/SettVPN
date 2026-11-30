using System.Diagnostics;
using SettVpn.Domain.Servers;
using SettVpn.Xray;

namespace SettVpn.Infrastructure.Xray;

public sealed record XrayStartResult(bool Success, string? Error)
{
    public static XrayStartResult Ok() => new(true, null);

    public static XrayStartResult Failed(string error) => new(false, error);
}

/// <summary>
/// Non-TUN xray lifecycle: write config, start `v2ray run -c`, stop and dispose.
/// Readiness/stability probes belong to the caller (Phase 3/4 contracts).
/// TUN uses a separate elevated path and is not handled here yet.
/// </summary>
public sealed class XrayProcessManager : IDisposable
{
    private readonly object _gate = new();
    private readonly string _executablePath;
    private readonly string _configPath;
    private readonly string _logPath;
    private Process? _process;

    public XrayProcessManager(string executablePath, string configPath, string logPath)
    {
        _executablePath = executablePath;
        _configPath = configPath;
        _logPath = logPath;
    }

    public string LogPath => _logPath;

    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                try
                {
                    return _process is { HasExited: false };
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            }
        }
    }

    public int? ProcessId
    {
        get
        {
            lock (_gate)
            {
                try
                {
                    return _process is { HasExited: false } ? _process.Id : null;
                }
                catch (InvalidOperationException)
                {
                    return null;
                }
            }
        }
    }

    public XrayStartResult Start(ServerConfig config, XrayOptions options)
    {
        Stop();

        var build = XrayConfigBuilder.Build(config, options with { LogPath = _logPath });
        if (!build.Success)
        {
            return XrayStartResult.Failed(build.SkipReason ?? "failed to generate xray config");
        }

        XrayConfigWriter.Write(_configPath, build.Config!);

        var startInfo = new ProcessStartInfo
        {
            FileName = _executablePath,
            Arguments = $"run -c \"{_configPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(_executablePath) ?? string.Empty,
        };

        try
        {
            var process = Process.Start(startInfo);
            if (process is null)
            {
                return XrayStartResult.Failed("v2ray process did not start");
            }

            lock (_gate)
            {
                _process = process;
            }

            return XrayStartResult.Ok();
        }
        catch (Exception ex)
        {
            return XrayStartResult.Failed(ex.Message);
        }
    }

    public void Stop()
    {
        Process? process;
        lock (_gate)
        {
            process = _process;
            _process = null;
        }

        if (process is null)
        {
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(3000);
            }
        }
        catch (Exception)
        {
            // Already exited or access denied: nothing to recover.
        }
        finally
        {
            process.Dispose();
        }
    }

    public void Dispose() => Stop();
}
