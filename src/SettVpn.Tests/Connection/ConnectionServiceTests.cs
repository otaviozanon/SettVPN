using SettVpn.Application.Status;
using SettVpn.Domain.Servers;
using SettVpn.Infrastructure.Connection;
using SettVpn.Infrastructure.Windows.Proxy;
using SettVpn.Infrastructure.Xray;
using SettVpn.Xray;

namespace SettVpn.Tests.Connection;

public sealed class ConnectionServiceTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"settvpn-conn-{Guid.NewGuid():N}");
    private readonly string _configPath;
    private readonly string _logPath;
    private readonly string _rootKey = $@"Software\SettVPN\Tests\{Guid.NewGuid():N}";

    public ConnectionServiceTests()
    {
        Directory.CreateDirectory(_directory);
        _configPath = Path.Combine(_directory, "config.json");
        _logPath = Path.Combine(_directory, "xray.log");
    }

    [Fact]
    public async Task Fails_when_the_executable_is_missing()
    {
        using var service = Create(Path.Combine(_directory, "nope.exe"));

        var result = await service.ConnectAsync(Vless());

        Assert.False(result.Connected);
        Assert.False(string.IsNullOrEmpty(result.Error));
        Assert.False(service.IsConnected);
    }

    [Fact]
    public async Task Fails_when_the_config_is_rejected()
    {
        using var service = Create(Path.Combine(_directory, "nope.exe"));

        var result = await service.ConnectAsync(Vless() with { Parameters = "type=xhttp" });

        Assert.False(result.Connected);
        Assert.Contains("xhttp", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Disconnect_is_safe_without_a_connection()
    {
        using var service = Create(Path.Combine(_directory, "nope.exe"));

        service.Disconnect();
        service.Disconnect();

        Assert.False(service.IsConnected);
    }

    private ConnectionService Create(string exe)
    {
        var manager = new XrayProcessManager(exe, _configPath, _logPath);
        var proxy = new SystemProxy(
            _rootKey + @"\Internet Settings",
            Path.Combine(_directory, "proxy-backup.json"),
            () => { });

        return new ConnectionService(
            manager,
            proxy,
            new StatusReporter(),
            new ConnectionOptions { EnableSystemProxy = false });
    }

    private static VlessConfig Vless() => new()
    {
        Uuid = "123e4567-e89b-12d3-a456-426614174000",
        Host = "127.0.0.1",
        Port = 1,
        Name = "test",
        RawUri = "vless://x",
    };

    public void Dispose()
    {
        try
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(_rootKey, throwOnMissingSubKey: false);
        }
        catch (Exception)
        {
            // Best-effort cleanup.
        }

        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}


