using SettVpn.Domain.Servers;
using SettVpn.Infrastructure.Xray;
using SettVpn.Xray;

namespace SettVpn.Tests.Xray;

public sealed class XrayProcessManagerTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"settvpn-process-{Guid.NewGuid():N}");
    private readonly string _configPath;
    private readonly string _logPath;

    public XrayProcessManagerTests()
    {
        Directory.CreateDirectory(_directory);
        _configPath = Path.Combine(_directory, "config.json");
        _logPath = Path.Combine(_directory, "xray.log");
    }

    [Fact]
    public void Reports_a_missing_executable_and_writes_the_config()
    {
        using var manager = new XrayProcessManager(
            Path.Combine(_directory, "does-not-exist.exe"),
            _configPath,
            _logPath);

        var result = manager.Start(Vless(), new XrayOptions { LogPath = _logPath });

        Assert.False(result.Success);
        Assert.False(string.IsNullOrEmpty(result.Error));
        Assert.False(manager.IsRunning);
        Assert.Null(manager.ProcessId);
        Assert.True(File.Exists(_configPath));
    }

    [Fact]
    public void Rejects_unsupported_config_before_starting()
    {
        using var manager = new XrayProcessManager(
            Path.Combine(_directory, "does-not-exist.exe"),
            _configPath,
            _logPath);

        var result = manager.Start(
            Vless() with { Parameters = "type=xhttp" },
            new XrayOptions { LogPath = _logPath });

        Assert.False(result.Success);
        Assert.Contains("xhttp", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(_configPath));
    }

    [Fact]
    public void Stopping_without_start_is_safe()
    {
        using var manager = new XrayProcessManager(
            Path.Combine(_directory, "does-not-exist.exe"),
            _configPath,
            _logPath);

        manager.Stop();
        manager.Stop();
        Assert.False(manager.IsRunning);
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
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
