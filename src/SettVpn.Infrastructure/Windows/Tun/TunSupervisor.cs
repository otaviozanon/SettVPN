using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Text.Json.Nodes;
using SettVpn.Domain.Servers;
using SettVpn.Infrastructure.Configuration;
using SettVpn.Infrastructure.Startup;
using SettVpn.Infrastructure.Windows.Firewall;
using SettVpn.Infrastructure.Xray;
using SettVpn.Xray;

namespace SettVpn.Infrastructure.Windows.Tun;

public sealed record TunSupervisorRequest(
    string XrayPath,
    string ConfigPath,
    string LogPath,
    string StopFile,
    string ReadyFile,
    string KillSwitchStatusFile,
    int ParentPid,
    bool KillSwitch);

public sealed record TunSupervisorState(int ParentPid, int SupervisorPid);

/// <summary>
/// Elevated TUN path: the UI starts a hidden copy of this exe with --supervise.
/// The supervisor owns xray, applies/restores the kill switch and exits when the
/// stop file appears or the parent dies, so no elevated process is left behind.
/// </summary>
public sealed class TunSupervisor : IDisposable
{
    private static readonly string Root = Path.Combine(AppPaths.DataDirectory, "tun");
    private static readonly string RequestPath = Path.Combine(Root, "request.json");
    private static readonly string StatePath = Path.Combine(Root, "state.json");
    private static readonly string StopPath = Path.Combine(Root, "stop.txt");
    private static readonly string ReadyPath = Path.Combine(Root, "ready.txt");
    private static readonly string KillSwitchPath = Path.Combine(Root, "killswitch.txt");
    private static readonly string ConfigPath = Path.Combine(Root, "config.json");
    private static readonly string XrayLogPath = Path.Combine(Root, "xray.log");
    private static readonly string SupervisorLogPath = Path.Combine(Root, "supervisor.log");
    private static readonly string XrayPidPath = Path.Combine(Root, "xray.pid");
    private static readonly string ConsoleLogPath = Path.Combine(Root, "xray-console.log");
    private static readonly string ProtectedConfigPath = Path.Combine(AppPaths.ProtectedBinDirectory, "config.json");
    private static readonly string RoutesPath = Path.Combine(AppPaths.ProtectedBinDirectory, "routes.txt");

    private Process? _process;

    public bool IsRunning
    {
        get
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

    public string LogPath => XrayLogPath;

    public XrayStartResult Start(ServerConfig config, XrayOptions options, bool killSwitch)
    {
        Directory.CreateDirectory(Root);

        var build = XrayConfigBuilder.Build(config, options with { Tun = true, LogPath = XrayLogPath });
        if (!build.Success)
        {
            return XrayStartResult.Failed(build.SkipReason ?? "failed to generate TUN config");
        }

        XrayConfigWriter.Write(ConfigPath, build.Config!);

        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe) || !File.Exists(exe)
            || Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            return XrayStartResult.Failed("TUN requires the packaged SettVPN.exe");
        }

        var request = new TunSupervisorRequest(
            AppPaths.XrayExecutable,
            ConfigPath,
            XrayLogPath,
            StopPath,
            ReadyPath,
            KillSwitchPath,
            Environment.ProcessId,
            killSwitch);

        File.WriteAllText(RequestPath, JsonSerializer.Serialize(request));
        Delete(ReadyPath);
        Delete(KillSwitchPath);
        Delete(StopPath);
        Delete(XrayPidPath);
        Delete(ConsoleLogPath);

        var startInfo = new ProcessStartInfo
        {
            FileName = exe,
            Arguments = $"--supervise \"{RequestPath}\"",
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = AppContext.BaseDirectory,
        };

        try
        {
            _process = Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            return XrayStartResult.Failed($"TUN requires admin: {ex.Message}");
        }

        if (_process is null)
        {
            return XrayStartResult.Failed("elevated supervisor did not start");
        }

        File.WriteAllText(StatePath, JsonSerializer.Serialize(
            new TunSupervisorState(Environment.ProcessId, _process.Id)));

        return XrayStartResult.Ok();
    }

    /// <summary>Tunnel is up; the supervisor may now block traffic (kill switch).</summary>
    public void MarkReady()
    {
        try
        {
            File.WriteAllText(ReadyPath, DateTimeOffset.Now.ToString("O"));
        }
        catch (Exception)
        {
            // The supervisor times out and reports failure; connection stays fail-open.
        }
    }

    /// <summary>Returns "ok", "fail" or "timeout".</summary>
    public string WaitForKillSwitch(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                if (File.Exists(KillSwitchPath))
                {
                    var text = File.ReadAllText(KillSwitchPath).Trim();
                    if (text.Length > 0)
                    {
                        return text;
                    }
                }
            }
            catch (Exception)
            {
                // Still being written; retry.
            }

            if (!IsRunning)
            {
                return "fail";
            }

            Thread.Sleep(250);
        }

        return "timeout";
    }

    /// <summary>Last startup error from xray/supervisor, for the UI status line.</summary>
    public string FailureTail()
    {
        try
        {
            var lines = new List<string>();
            foreach (var path in new[] { ConsoleLogPath, SupervisorLogPath })
            {
                if (!File.Exists(path))
                {
                    continue;
                }

                lines.AddRange(File.ReadLines(path).TakeLast(120));
            }

            var interesting = lines
                .Where(line => line.Contains("Failed to start", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("bind:", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("failed to", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("error", StringComparison.OrdinalIgnoreCase))
                .TakeLast(2)
                .ToArray();

            if (interesting.Length == 0)
            {
                return string.Empty;
            }

            var text = string.Join(" | ", interesting);
            return " | " + (text.Length > 300 ? text[..300] + "..." : text);
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    public void Stop()
    {
        try
        {
            File.WriteAllText(StopPath, "1");
        }
        catch (Exception)
        {
            // Fall back to killing the process.
        }

        try
        {
            if (_process is { HasExited: false } && !_process.WaitForExit(6000))
            {
                _process.Kill(entireProcessTree: true);
                _process.WaitForExit(3000);
            }
        }
        catch (Exception)
        {
            // Process already gone.
        }
        finally
        {
            _process?.Dispose();
            _process = null;
            Delete(StatePath);
            Delete(StopPath);
            Delete(ReadyPath);
            Delete(KillSwitchPath);
            Delete(RequestPath);
        }
    }

    public void Dispose() => Stop();

    /// <summary>Cleans a previous crashed TUN session; asks for UAC only if state may be left behind.</summary>
    public static void CleanupOrphan()
    {
        try
        {
            var dirty = File.Exists(XrayPidPath) || File.Exists(RoutesPath) || new KillSwitchService().IsActive;

            if (File.Exists(StatePath))
            {
                TunSupervisorState? state = null;
                try
                {
                    state = JsonSerializer.Deserialize<TunSupervisorState>(File.ReadAllText(StatePath));
                }
                catch (Exception)
                {
                    // Unreadable state: still stop whatever supervisor is alive.
                }

                File.WriteAllText(StopPath, "1");

                if (state?.SupervisorPid > 0)
                {
                    try
                    {
                        using var process = Process.GetProcessById(state.SupervisorPid);
                        if (!process.WaitForExit(4000))
                        {
                            process.Kill(entireProcessTree: true);
                        }
                    }
                    catch (Exception)
                    {
                        // Already exited.
                    }
                }

                Delete(StatePath);
                Delete(StopPath);
                Delete(ReadyPath);
                Delete(KillSwitchPath);
                Delete(RequestPath);
            }

            if (dirty)
            {
                RunCleanupElevated();
            }
        }
        catch (Exception)
        {
            // Startup cleanup must never block the UI.
        }
    }

    /// <summary>Body of the elevated `--cleanup-tun` process: kill the orphan xray and restore the firewall.</summary>
    public static void CleanupElevated()
    {
        try
        {
            if (File.Exists(XrayPidPath)
                && int.TryParse(File.ReadAllText(XrayPidPath).Trim(), out var xrayPid))
            {
                try
                {
                    using var xray = Process.GetProcessById(xrayPid);
                    if (!xray.HasExited && xray.ProcessName.Equals("v2ray", StringComparison.OrdinalIgnoreCase))
                    {
                        xray.Kill(entireProcessTree: true);
                        xray.WaitForExit(3000);
                    }
                }
                catch (Exception)
                {
                    // Already gone.
                }
            }
        }
        catch (Exception)
        {
            // Best-effort.
        }

        RemoveProxyRoutes(_ => { });

        try
        {
            new KillSwitchService().Restore();
        }
        catch (Exception)
        {
            // Firewall restore is idempotent and also runs on the next start.
        }

        Delete(XrayPidPath);
        Delete(StatePath);
        Delete(StopPath);
        Delete(ReadyPath);
        Delete(KillSwitchPath);
        Delete(RequestPath);
    }

    private static void RunCleanupElevated()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
            {
                return;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                Arguments = "--cleanup-tun",
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            });
        }
        catch (Exception)
        {
            // User declined UAC: the next start tries again.
        }
    }

    /// <summary>Body of the elevated `--supervise` process. Returns an exit code.</summary>
    public static int Run(string requestPath)
    {
        void Log(string message)
        {
            try
            {
                File.AppendAllText(SupervisorLogPath, $"{DateTime.Now:HH:mm:ss} {message}{Environment.NewLine}");
            }
            catch (Exception)
            {
                // Logging is diagnostic only.
            }
        }

        try
        {
            var request = JsonSerializer.Deserialize<TunSupervisorRequest>(File.ReadAllText(requestPath));
            if (request is null)
            {
                return 2;
            }

            if (!IsValidRequest(request, requestPath))
            {
                Log("error: request paths outside the tun folder - refusing to start");
                return 2;
            }

            var configJson = File.ReadAllText(request.ConfigPath);
            if (!IsValidConfig(configJson, request.LogPath))
            {
                Log("error: config log paths are not allowed - refusing to start");
                return 2;
            }

            var xrayPath = EnvironmentInitializer.InitializeProtected();
            if (xrayPath is null)
            {
                Log("error: failed to prepare protected xray binaries");
                return 3;
            }

            File.WriteAllText(ProtectedConfigPath, configJson);

            Delete(request.StopFile);
            Delete(request.ReadyFile);
            Delete(request.KillSwitchStatusFile);
            Log($"start pid={Environment.ProcessId} parent={request.ParentPid} killswitch={request.KillSwitch}");

            var xrayStart = new ProcessStartInfo
            {
                FileName = xrayPath,
                Arguments = $"run -c \"{ProtectedConfigPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = AppPaths.ProtectedBinDirectory,
            };

            var logLock = new object();
            void Append(string prefix, string? line)
            {
                if (string.IsNullOrEmpty(line))
                {
                    return;
                }

                lock (logLock)
                {
                    try
                    {
                        File.AppendAllText(ConsoleLogPath, $"{DateTime.Now:HH:mm:ss} {prefix}{line}{Environment.NewLine}");
                    }
                    catch (Exception)
                    {
                        // Diagnostics only.
                    }
                }
            }

            using var xray = new Process { StartInfo = xrayStart, EnableRaisingEvents = true };
            xray.OutputDataReceived += (_, e) => Append("OUT ", e.Data);
            xray.ErrorDataReceived += (_, e) => Append("ERR ", e.Data);
            xray.Start();
            xray.BeginOutputReadLine();
            xray.BeginErrorReadLine();

            try
            {
                File.WriteAllText(XrayPidPath, xray.Id.ToString());
            }
            catch (Exception)
            {
                // Orphan cleanup falls back to the process tree kill.
            }

            var tunAdapter = WaitForTunAdapter(TimeSpan.FromSeconds(10));
            if (tunAdapter is null)
            {
                Log("tun adapter not found");
            }
            else
            {
                EnsureTunRouting(tunAdapter, configJson, Log);
            }

            var killSwitch = new KillSwitchService();
            var applied = false;

            try
            {
                while (!File.Exists(request.StopFile) && !xray.HasExited && ParentAlive(request.ParentPid))
                {
                    if (request.KillSwitch && !applied && File.Exists(request.ReadyFile))
                    {
                        var ids = NetworkInterface.GetAllNetworkInterfaces()
                            .Where(nic => nic.Description.Contains("Wintun", StringComparison.OrdinalIgnoreCase)
                                || nic.Description.Contains("Xray", StringComparison.OrdinalIgnoreCase))
                            .Select(nic => nic.Id)
                            .ToArray();

                        applied = killSwitch.Enable(xrayPath, ids);
                        File.WriteAllText(request.KillSwitchStatusFile, applied ? "ok" : "fail");
                        Log(applied ? "kill switch active" : "kill switch failed");
                    }

                    Thread.Sleep(250);
                }
            }
            finally
            {
                try
                {
                    if (!xray.HasExited)
                    {
                        xray.Kill(entireProcessTree: true);
                        xray.WaitForExit(3000);
                    }
                }
                catch (Exception)
                {
                    // Already exited.
                }

                Thread.Sleep(200);

                RemoveProxyRoutes(Log);

                if (applied || killSwitch.IsActive)
                {
                    killSwitch.Restore();
                }

                Delete(ProtectedConfigPath);
                Delete(request.ReadyFile);
                Delete(request.KillSwitchStatusFile);
                Delete(request.StopFile);
                Delete(XrayPidPath);
                Log("supervisor exit");
            }

            return 0;
        }
        catch (Exception ex)
        {
            Log($"fatal: {ex}");
            return 1;
        }
    }

    private static NetworkInterface? WaitForTunAdapter(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var adapter = NetworkInterface.GetAllNetworkInterfaces()
                .FirstOrDefault(nic => nic.OperationalStatus == OperationalStatus.Up
                    && (nic.Description.Contains("Wintun", StringComparison.OrdinalIgnoreCase)
                        || nic.Description.Contains("Xray", StringComparison.OrdinalIgnoreCase)));

            if (adapter is not null)
            {
                return adapter;
            }

            Thread.Sleep(250);
        }

        return null;
    }

    /// <summary>
    /// Xray 26.3.27 creates the adapter but does not apply gateway/routes on Windows 11
    /// 26200 (autoSystemRoutingTable is ignored). Assign the address and default route
    /// ourselves; autoOutboundsInterface still keeps xray's own sockets off the TUN.
    /// </summary>
    private static void EnsureTunRouting(NetworkInterface adapter, string configJson, Action<string> log)
    {
        try
        {
            var properties = adapter.GetIPProperties();
            var tunIndex = properties.GetIPv4Properties()?.Index ?? 0;
            var physical = FindPhysicalDefaultRoute(tunIndex);
            if (physical is not null)
            {
                ExcludeProxyServers(physical.Value.Gateway, physical.Value.Index, configJson, log);
            }

            var hasRealIpv4 = properties.UnicastAddresses.Any(address =>
                address.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
                && !address.Address.ToString().StartsWith("169.254.", StringComparison.Ordinal));

            if (!hasRealIpv4)
            {
                Run("netsh.exe", $"interface ip set address name=\"{adapter.Name}\" static 10.0.0.1 255.255.0.0");
                Thread.Sleep(400);
            }

            if (tunIndex > 0)
            {
                Run("route.exe", $"add 0.0.0.0 mask 0.0.0.0 0.0.0.0 if {tunIndex} metric 1");
                Run("netsh.exe", $"interface ip set dns name=\"{adapter.Name}\" static 1.1.1.1 primary");
                Run("netsh.exe", $"interface ip add dns name=\"{adapter.Name}\" 8.8.8.8 index=2");
            }

            log($"tun routing: if={tunIndex} ipv4={hasRealIpv4} physical={(physical is null ? "none" : physical.Value.Index.ToString())}");
        }
        catch (Exception ex)
        {
            log($"tun routing failed: {ex.Message}");
        }
    }

    private static (string Gateway, int Index)? FindPhysicalDefaultRoute(int tunIndex)
    {
        var output = Run("route.exe", "print -4");
        (string Gateway, int Index, int Metric)? best = null;

        foreach (var line in output.Split('\n'))
        {
            var columns = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (columns.Length < 5
                || columns[0] != "0.0.0.0"
                || columns[1] != "0.0.0.0"
                || !int.TryParse(columns[4], out var metric))
            {
                continue;
            }

            var interfaceIp = columns[3];
            var nic = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(candidate =>
                candidate.GetIPProperties().UnicastAddresses.Any(address =>
                    address.Address.ToString() == interfaceIp));

            var index = nic?.GetIPProperties().GetIPv4Properties()?.Index ?? 0;
            if (index <= 0 || index == tunIndex)
            {
                continue;
            }

            if (best is null || metric < best.Value.Metric)
            {
                best = (columns[2], index, metric);
            }
        }

        return best is null ? null : (best.Value.Gateway, best.Value.Index);
    }

    /// <summary>Keep xray's own connection to the proxy server outside the TUN.</summary>
    private static void ExcludeProxyServers(string gateway, int physicalIndex, string json, Action<string> log)
    {
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(json);
            var addresses = new List<string>();

            if (document.RootElement.TryGetProperty("outbounds", out var outbounds))
            {
                foreach (var outbound in outbounds.EnumerateArray())
                {
                    if (!outbound.TryGetProperty("settings", out var settings))
                    {
                        continue;
                    }

                    foreach (var listName in new[] { "servers", "vnext" })
                    {
                        if (!settings.TryGetProperty(listName, out var list) || list.ValueKind != System.Text.Json.JsonValueKind.Array)
                        {
                            continue;
                        }

                        foreach (var server in list.EnumerateArray())
                        {
                            if (server.TryGetProperty("address", out var address))
                            {
                                addresses.Add(address.GetString() ?? string.Empty);
                            }
                        }
                    }
                }
            }

            var routes = new List<string>();
            foreach (var host in addresses.Where(host => host.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                System.Net.IPAddress[] resolved;
                if (System.Net.IPAddress.TryParse(host, out var literal))
                {
                    resolved = [literal];
                }
                else
                {
                    try { resolved = System.Net.Dns.GetHostAddresses(host); }
                    catch (Exception) { continue; }
                }

                routes.AddRange(resolved
                    .Where(ip => ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    .Select(ip => $"{ip} {gateway}"));
            }

            routes = routes.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            File.WriteAllLines(RoutesPath, routes);

            foreach (var (ip, routeGateway) in ParseRouteLines(routes))
            {
                Run("route.exe", $"add {ip} mask 255.255.255.255 {routeGateway} if {physicalIndex} metric 1");
            }

            log($"proxy server routes: {addresses.Count}");
        }
        catch (Exception ex)
        {
            log($"proxy server route failed: {ex.Message}");
        }
    }

    /// <summary>Deletes the host routes added by <see cref="ExcludeProxyServers"/> (also after a crash).</summary>
    private static void RemoveProxyRoutes(Action<string> log)
    {
        try
        {
            if (!File.Exists(RoutesPath))
            {
                return;
            }

            var routes = ParseRouteLines(File.ReadAllLines(RoutesPath));
            foreach (var (ip, gateway) in routes)
            {
                Run("route.exe", $"delete {ip} mask 255.255.255.255 {gateway}");
            }

            Delete(RoutesPath);
            log($"proxy server routes removed: {routes.Count}");
        }
        catch (Exception ex)
        {
            log($"proxy server route cleanup failed: {ex.Message}");
        }
    }

    /// <summary>Parses "ip gateway" lines; only literal IPv4 pairs are accepted.</summary>
    public static IReadOnlyList<(string Ip, string Gateway)> ParseRouteLines(IEnumerable<string> lines)
    {
        var result = new List<(string Ip, string Gateway)>();
        foreach (var line in lines)
        {
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2
                && System.Net.IPAddress.TryParse(parts[0], out var ip)
                && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
                && System.Net.IPAddress.TryParse(parts[1], out var gateway)
                && gateway.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            {
                result.Add((ip.ToString(), gateway.ToString()));
            }
        }

        return result;
    }

    /// <summary>All request paths must sit in the request folder under the names the UI writes.</summary>
    public static bool IsValidRequest(TunSupervisorRequest request, string requestPath)
    {
        try
        {
            var root = Path.GetDirectoryName(Path.GetFullPath(requestPath));
            if (string.IsNullOrEmpty(root))
            {
                return false;
            }

            bool Expected(string? path, string expected) =>
                !string.IsNullOrEmpty(path)
                && string.Equals(
                    Path.GetFullPath(path),
                    Path.Combine(root, Path.GetFileName(expected)),
                    StringComparison.OrdinalIgnoreCase);

            return Expected(request.ConfigPath, ConfigPath)
                && Expected(request.LogPath, XrayLogPath)
                && Expected(request.StopFile, StopPath)
                && Expected(request.ReadyFile, ReadyPath)
                && Expected(request.KillSwitchStatusFile, KillSwitchPath);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>xray runs as admin: its log files may only point at the expected log (or be disabled).</summary>
    public static bool IsValidConfig(string configJson, string expectedLogPath)
    {
        try
        {
            if (JsonNode.Parse(configJson) is not JsonObject root)
            {
                return false;
            }

            if (root["log"] is not JsonObject log)
            {
                return root["log"] is null;
            }

            foreach (var key in new[] { "access", "error" })
            {
                var node = log[key];
                if (node is null)
                {
                    continue;
                }

                var value = node.GetValueKind() == JsonValueKind.String ? node.GetValue<string>() : null;
                if (value is null)
                {
                    return false;
                }

                if (value.Length == 0 || value.Equals("none", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!string.Equals(Path.GetFullPath(value), Path.GetFullPath(expectedLogPath), StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string Run(string file, string arguments)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = file,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            });

            if (process is null)
            {
                return string.Empty;
            }

            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(5000);
            return output;
        }
        catch (Exception)
        {
            // Route setup is verified by the readiness probe; failures surface there.
            return string.Empty;
        }
    }

    private static bool ParentAlive(int pid)    {
        try
        {
            using var parent = Process.GetProcessById(pid);
            return !parent.HasExited;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception)
        {
            // Leftovers are overwritten on the next run.
        }
    }
}
