using Microsoft.Win32;

namespace SettVpn.Infrastructure.Windows.AutoStart;

/// <summary>
/// Port of the Run-key half of Set-AutoStart/Test-AutoStart. The scheduled task with
/// highest privileges is still pending (Phase 4b) and is required for silent UAC-free
/// startup on admin accounts.
/// </summary>
public sealed class AutoStartService
{
    public const string DefaultRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "SettVPN";

    private readonly string _runKeyPath;
    private readonly ScheduledTaskService _tasks;
    private readonly string _taskName;

    public AutoStartService(
        string? runKeyPath = null,
        ScheduledTaskService? tasks = null,
        string taskName = "SettVPN")
    {
        _runKeyPath = runKeyPath ?? DefaultRunKey;
        _tasks = tasks ?? new ScheduledTaskService();
        _taskName = taskName;
    }

    /// <summary>Task with highest privileges wins; Run key is the fallback.</summary>
    public async Task<bool> IsEnabledAsync(string? exePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(exePath))
        {
            return false;
        }

        var command = await _tasks.GetCommandAsync(_taskName, cancellationToken).ConfigureAwait(false);
        if (command is not null && SameExecutable(command, exePath))
        {
            return true;
        }

        return IsEnabled(exePath);
    }

    public async Task<bool> SetEnabledAsync(
        bool enabled,
        string? exePath,
        CancellationToken cancellationToken = default)
    {
        if (!enabled)
        {
            await _tasks.DeleteAsync(_taskName, cancellationToken).ConfigureAwait(false);
            return SetEnabled(false, exePath)
                && !await _tasks.ExistsAsync(_taskName, cancellationToken).ConfigureAwait(false);
        }

        if (string.IsNullOrEmpty(exePath))
        {
            return false;
        }

        if (await _tasks.CreateAsync(_taskName, exePath, cancellationToken).ConfigureAwait(false))
        {
            return true;
        }

        return SetEnabled(true, exePath);
    }

    public bool IsEnabled(string? exePath)
    {
        if (string.IsNullOrEmpty(exePath))
        {
            return false;
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(_runKeyPath, writable: false);
            var stored = key?.GetValue(ValueName) as string;
            return stored is not null && SameExecutable(stored, exePath);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public bool SetEnabled(bool enabled, string? exePath)
    {
        try
        {
            if (!enabled)
            {
                using var deleteKey = Registry.CurrentUser.OpenSubKey(_runKeyPath, writable: true);
                deleteKey?.DeleteValue(ValueName, throwOnMissingValue: false);
                return true;
            }

            if (string.IsNullOrEmpty(exePath))
            {
                return false;
            }

            using var key = Registry.CurrentUser.CreateSubKey(_runKeyPath, writable: true);
            key.SetValue(ValueName, $"\"{exePath}\"", RegistryValueKind.String);
            return IsEnabled(exePath);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool SameExecutable(string stored, string exePath)
    {
        var storedPath = stored.Trim().Trim('"');
        return string.Equals(storedPath, exePath.Trim().Trim('"'), StringComparison.OrdinalIgnoreCase);
    }
}
