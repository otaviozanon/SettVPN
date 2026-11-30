using System.Diagnostics;
using System.Text.Json;
using SettVpn.Infrastructure.Configuration;

namespace SettVpn.Infrastructure.Xray;

/// <summary>
/// Tracks the proxy-mode xray PID so a crash (UI killed without Dispose) does not
/// leave an orphan holding ports 10808/10809/10085 and breaking the next connect.
/// </summary>
public static class XrayStateStore
{
    private static readonly string StatePath = Path.Combine(AppPaths.DataDirectory, "xray-state.json");

    private sealed record State(int Pid);

    public static void Save(int pid)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDirectory);
            File.WriteAllText(StatePath, JsonSerializer.Serialize(new State(pid)));
        }
        catch (Exception)
        {
            // The port preflight still protects the next connect.
        }
    }

    public static void Clear()
    {
        try
        {
            File.Delete(StatePath);
        }
        catch (Exception)
        {
            // Stale state is retried on the next start.
        }
    }

    public static void CleanupOrphans()
    {
        try
        {
            if (File.Exists(StatePath))
            {
                var state = JsonSerializer.Deserialize<State>(File.ReadAllText(StatePath));
                if (state?.Pid > 0)
                {
                    using var process = Process.GetProcessById(state.Pid);
                    if (!process.HasExited
                        && process.ProcessName.Equals("v2ray", StringComparison.OrdinalIgnoreCase))
                    {
                        process.Kill(entireProcessTree: true);
                        process.WaitForExit(3000);
                    }
                }
            }
        }
        catch (Exception)
        {
            // Already exited or not our process anymore.
        }

        Clear();
    }
}
