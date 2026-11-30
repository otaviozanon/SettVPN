using System.Net;
using System.Net.Sockets;
using Microsoft.Win32;
using SettVpn.Infrastructure.Windows.Proxy;

namespace SettVpn.Tests.Windows;

public sealed class SystemProxyTests : IDisposable
{
    private readonly string _rootKey = $@"Software\SettVPN\Tests\{Guid.NewGuid():N}";
    private readonly string _registryPath;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"settvpn-proxy-{Guid.NewGuid():N}");
    private readonly string _backupFile;

    public SystemProxyTests()
    {
        _registryPath = _rootKey + @"\Internet Settings";
        Directory.CreateDirectory(_directory);
        _backupFile = Path.Combine(_directory, "proxy-backup.json");
    }

    [Fact]
    public void Proxy_override_keeps_corporate_entries_and_adds_localhost_once()
    {
        var result = SystemProxy.NewProxyOverride("*.corp.com;localhost");

        Assert.Equal("*.corp.com;localhost;<local>;127.*", result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Proxy_override_handles_empty_input(string? current)
    {
        Assert.Equal("<local>;127.*;localhost", SystemProxy.NewProxyOverride(current));
    }

    [Fact]
    public async Task Enable_backs_up_and_disable_restores_the_previous_values()
    {
        SetRegistry(enable: 0, server: "http=corp:8080", proxyOverride: "*.corp.com");
        var notifications = 0;
        var proxy = new SystemProxy(_registryPath, _backupFile, () => notifications++);
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        Assert.True(await proxy.EnableAsync(port));
        Assert.True(File.Exists(_backupFile));

        var enabled = ReadRegistry();
        Assert.Equal(1, enabled.Enable);
        Assert.Equal($"http=127.0.0.1:{port};https=127.0.0.1:{port}", enabled.Server);
        Assert.Contains("*.corp.com", enabled.Override);
        Assert.Contains("localhost", enabled.Override);
        Assert.True(notifications >= 1);

        Assert.True(proxy.Disable());
        Assert.False(File.Exists(_backupFile));

        var restored = ReadRegistry();
        Assert.Equal(0, restored.Enable);
        Assert.Equal("http=corp:8080", restored.Server);
        Assert.Equal("*.corp.com", restored.Override);
    }

    [Fact]
    public async Task Refuses_to_enable_when_nothing_listens_on_the_proxy_port()
    {
        SetRegistry(enable: 0, server: "http=corp:8080", proxyOverride: "*.corp.com");
        var proxy = new SystemProxy(
            _registryPath,
            _backupFile,
            () => { },
            (_, _) => Task.FromResult(false));

        Assert.False(await proxy.EnableAsync(12999));
        Assert.False(File.Exists(_backupFile));
        Assert.Equal("http=corp:8080", ReadRegistry().Server);
    }

    [Fact]
    public void Restore_orphan_applies_the_backup_and_removes_it()
    {
        SetRegistry(enable: 1, server: "http=127.0.0.1:9999", proxyOverride: "<local>");
        File.WriteAllText(_backupFile, """{"Enable":0,"Server":"http=corp:8080","Override":"*.corp.com"}""");
        var proxy = new SystemProxy(_registryPath, _backupFile, () => { });

        Assert.True(proxy.RestoreOrphan());
        Assert.False(File.Exists(_backupFile));

        var restored = ReadRegistry();
        Assert.Equal(0, restored.Enable);
        Assert.Equal("http=corp:8080", restored.Server);
        Assert.Equal("*.corp.com", restored.Override);
    }

    [Fact]
    public void Disable_without_backup_does_nothing()
    {
        var proxy = new SystemProxy(_registryPath, _backupFile, () => { });

        Assert.False(proxy.Disable());
        Assert.False(proxy.RestoreOrphan());
    }

    private static int ClosedPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private void SetRegistry(int enable, string server, string proxyOverride)
    {
        using var key = Registry.CurrentUser.CreateSubKey(_registryPath, writable: true);
        key.SetValue("ProxyEnable", enable, RegistryValueKind.DWord);
        key.SetValue("ProxyServer", server, RegistryValueKind.String);
        key.SetValue("ProxyOverride", proxyOverride, RegistryValueKind.String);
    }

    private (int Enable, string Server, string Override) ReadRegistry()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_registryPath);
        Assert.NotNull(key);
        return (
            Convert.ToInt32(key.GetValue("ProxyEnable")),
            key.GetValue("ProxyServer") as string ?? string.Empty,
            key.GetValue("ProxyOverride") as string ?? string.Empty);
    }

    public void Dispose()
    {
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(_rootKey, throwOnMissingSubKey: false);
            using (var parent = Registry.CurrentUser.OpenSubKey(@"Software\SettVPN"))
            {
                if (parent is { SubKeyCount: 0, ValueCount: 0 })
                {
                    Registry.CurrentUser.DeleteSubKey(@"Software\SettVPN");
                }
            }
        }
        catch (Exception)
        {
            // Registry cleanup is best-effort.
        }

        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}



