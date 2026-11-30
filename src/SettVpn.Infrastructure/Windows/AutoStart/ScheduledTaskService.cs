using System.Xml.Linq;
using SettVpn.Infrastructure.Processes;

namespace SettVpn.Infrastructure.Windows.AutoStart;

/// <summary>
/// Scheduled task with highest privileges: on admin accounts Windows starts the app at
/// logon without a UAC prompt. Uses schtasks, no PowerShell runtime.
/// </summary>
public sealed class ScheduledTaskService
{
    private readonly ICommandRunner _runner;

    public ScheduledTaskService(ICommandRunner? runner = null)
    {
        _runner = runner ?? new ProcessCommandRunner();
    }

    public async Task<bool> ExistsAsync(string taskName, CancellationToken cancellationToken = default)
    {
        var result = await _runner.RunAsync(
            "schtasks.exe",
            $"/query /tn \"{taskName}\"",
            cancellationToken).ConfigureAwait(false);

        return result.ExitCode == 0;
    }

    /// <summary>Reads the executable from the task XML (language independent).</summary>
    public async Task<string?> GetCommandAsync(string taskName, CancellationToken cancellationToken = default)
    {
        var result = await _runner.RunAsync(
            "schtasks.exe",
            $"/query /tn \"{taskName}\" /xml",
            cancellationToken).ConfigureAwait(false);

        if (result.ExitCode != 0)
        {
            return null;
        }

        try
        {
            var document = XDocument.Parse(result.Output);
            var command = document.Descendants()
                .FirstOrDefault(element => element.Name.LocalName == "Command")
                ?.Value;

            return command?.Trim().Trim('"');
        }
        catch (Exception)
        {
            return null;
        }
    }

    public async Task<bool> CreateAsync(
        string taskName,
        string exePath,
        CancellationToken cancellationToken = default)
    {
        var arguments =
            $"/create /tn \"{taskName}\" /tr \"\\\"{exePath}\\\"\" /sc onlogon /rl highest /f";

        var result = await _runner.RunAsync("schtasks.exe", arguments, cancellationToken).ConfigureAwait(false);
        return result.ExitCode == 0 && await ExistsAsync(taskName, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> DeleteAsync(string taskName, CancellationToken cancellationToken = default)
    {
        var result = await _runner.RunAsync(
            "schtasks.exe",
            $"/delete /tn \"{taskName}\" /f",
            cancellationToken).ConfigureAwait(false);

        return result.ExitCode == 0;
    }
}
