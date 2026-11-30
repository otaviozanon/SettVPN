using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;
using SettVpn.Infrastructure.Configuration;
using SettVpn.Infrastructure.Networking;

namespace SettVpn.Infrastructure.Windows.Proxy;

public sealed record ProxyBackup(int Enable, string Server, string Override);

/// <summary>
/// Port of Enable-SystemProxy/Disable-SystemProxy/Restore-OrphanProxy. WinINET
/// settings live in HKCU; the previous values are backed up to disk so a crash can
/// be repaired on the next start.
/// </summary>
public sealed class SystemProxy
{
    public const string DefaultRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";

    private readonly string _registryPath;
    private readonly string _backupFile;
    private readonly Action _notify;
    private readonly Func<int, CancellationToken, Task<bool>> _portProbe;

    public SystemProxy(
        string? registryPath = null,
        string? backupFile = null,
        Action? notify = null,
        Func<int, CancellationToken, Task<bool>>? portProbe = null)
    {
        _registryPath = registryPath ?? DefaultRegistryPath;
        _backupFile = backupFile ?? Path.Combine(AppPaths.DataDirectory, "proxy-backup.json");
        _notify = notify ?? NotifySettingsChanged;
        _portProbe = portProbe ?? ((port, token) =>
            PortProbe.IsOpenAsync(port, TimeSpan.FromMilliseconds(700), token));
    }

    public string BackupFile => _backupFile;

    public async Task<bool> EnableAsync(
        int httpPort,
        CancellationToken cancellationToken = default)
    {
        if (httpPort <= 0 || !await _portProbe(httpPort, cancellationToken))
        {
            return false;
        }

        var current = ReadCurrent();
        if (!File.Exists(_backupFile))
        {
            WriteBackup(current);
        }

        var backup = ReadBackup();
        if (backup is null)
        {
            return false;
        }

        WriteRegistry(
            enable: 1,
            server: $"http=127.0.0.1:{httpPort};https=127.0.0.1:{httpPort}",
            proxyOverride: NewProxyOverride(backup.Override));

        return true;
    }

    public bool Disable()
    {
        var backup = ReadBackup();
        if (backup is null)
        {
            return false;
        }

        WriteRegistry(backup.Enable, backup.Server, backup.Override);
        DeleteBackup();
        return true;
    }

    /// <summary>Restores a proxy left enabled by a previous crash; returns true when it acted.</summary>
    public bool RestoreOrphan()
    {
        var backup = ReadBackup();
        if (backup is null)
        {
            return false;
        }

        WriteRegistry(backup.Enable, backup.Server, backup.Override);
        DeleteBackup();
        return true;
    }

    /// <summary>Returns true when the proxy is now enabled.</summary>
    public async Task<bool> ToggleAsync(int httpPort, CancellationToken cancellationToken = default)
    {
        if (File.Exists(_backupFile))
        {
            Disable();
            return false;
        }

        return await EnableAsync(httpPort, cancellationToken);
    }

    /// <summary>Port of New-ProxyOverride: keep corporate bypass entries, force localhost direct.</summary>
    public static string NewProxyOverride(string? current)
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(current))
        {
            parts.AddRange(current.Split(';', StringSplitOptions.RemoveEmptyEntries));
        }

        foreach (var required in new[] { "<local>", "127.*", "localhost" })
        {
            if (!parts.Contains(required, StringComparer.OrdinalIgnoreCase))
            {
                parts.Add(required);
            }
        }

        return string.Join(';', parts);
    }

    private ProxyBackup ReadCurrent()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_registryPath, writable: false);
        var enable = ReadInt(key, "ProxyEnable");
        var server = ReadString(key, "ProxyServer");
        var proxyOverride = ReadString(key, "ProxyOverride");
        return new ProxyBackup(enable, server, proxyOverride);
    }

    private void WriteRegistry(int enable, string server, string proxyOverride)
    {
        using var key = Registry.CurrentUser.CreateSubKey(_registryPath, writable: true);
        key.SetValue("ProxyEnable", enable, RegistryValueKind.DWord);

        if (!string.IsNullOrEmpty(server))
        {
            key.SetValue("ProxyServer", server, RegistryValueKind.String);
        }

        key.SetValue("ProxyOverride", proxyOverride, RegistryValueKind.String);
        _notify();
    }

    private static int ReadInt(RegistryKey? key, string name)
    {
        try
        {
            return key?.GetValue(name) is { } value ? Convert.ToInt32(value) : 0;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private static string ReadString(RegistryKey? key, string name)
    {
        try
        {
            return key?.GetValue(name) as string ?? string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    private ProxyBackup? ReadBackup()
    {
        try
        {
            if (!File.Exists(_backupFile))
            {
                return null;
            }

            var raw = File.ReadAllText(_backupFile);
            return string.IsNullOrWhiteSpace(raw)
                ? null
                : JsonSerializer.Deserialize<ProxyBackup>(raw);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private void WriteBackup(ProxyBackup backup)
    {
        try
        {
            var directory = Path.GetDirectoryName(_backupFile);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(_backupFile, JsonSerializer.Serialize(backup));
        }
        catch (Exception)
        {
            // Without a backup we must not enable the proxy; EnableAsync reads it back.
        }
    }

    private void DeleteBackup()
    {
        try
        {
            File.Delete(_backupFile);
        }
        catch (Exception)
        {
            // Stale backup is repaired on the next start.
        }
    }

    private static void NotifySettingsChanged()
    {
        try
        {
            InternetSetOption(IntPtr.Zero, 39, IntPtr.Zero, 0); // INTERNET_OPTION_SETTINGS_CHANGED
            InternetSetOption(IntPtr.Zero, 37, IntPtr.Zero, 0); // INTERNET_OPTION_REFRESH
        }
        catch (Exception)
        {
            // Notification is best-effort; the registry values are already written.
        }
    }

    [DllImport("wininet.dll", SetLastError = true)]
    private static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);
}
