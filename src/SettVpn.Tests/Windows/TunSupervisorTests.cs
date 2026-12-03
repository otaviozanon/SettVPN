using SettVpn.Infrastructure.Windows.Tun;

namespace SettVpn.Tests.Windows;

public sealed class TunSupervisorTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "settvpn-tun-test");
    private static readonly string RequestPath = Path.Combine(Root, "request.json");
    private static readonly string LogPath = Path.Combine(Root, "xray.log");

    private static TunSupervisorRequest Request(
        string? config = null,
        string? log = null,
        string? stop = null) => new(
            @"C:\anything\v2ray.exe",
            config ?? Path.Combine(Root, "config.json"),
            log ?? LogPath,
            stop ?? Path.Combine(Root, "stop.txt"),
            Path.Combine(Root, "ready.txt"),
            Path.Combine(Root, "killswitch.txt"),
            1234,
            true);

    [Fact]
    public void Request_with_expected_paths_is_valid()
    {
        Assert.True(TunSupervisor.IsValidRequest(Request(), RequestPath));
    }

    [Fact]
    public void Request_ignores_xray_path()
    {
        var request = Request() with { XrayPath = @"C:\Users\evil\payload.exe" };

        Assert.True(TunSupervisor.IsValidRequest(request, RequestPath));
    }

    [Theory]
    [InlineData(@"C:\Windows\System32\config.json")]
    [InlineData(@"..\config.json")]
    [InlineData("other.json")]
    [InlineData("")]
    public void Config_outside_request_folder_is_rejected(string config)
    {
        var path = config.Length == 0 || Path.IsPathRooted(config) ? config : Path.Combine(Root, config);

        Assert.False(TunSupervisor.IsValidRequest(Request(config: path), RequestPath));
    }

    [Fact]
    public void Traversal_in_stop_file_is_rejected()
    {
        var stop = Path.Combine(Root, "..", "stop.txt");

        Assert.False(TunSupervisor.IsValidRequest(Request(stop: stop), RequestPath));
    }

    [Fact]
    public void Config_with_expected_log_is_valid()
    {
        var json = $$"""{ "log": { "loglevel": "warning", "error": {{System.Text.Json.JsonSerializer.Serialize(LogPath)}} }, "outbounds": [] }""";

        Assert.True(TunSupervisor.IsValidConfig(json, LogPath));
    }

    [Theory]
    [InlineData("""{ "log": { "error": "C:\\Windows\\System32\\drivers\\etc\\hosts" } }""")]
    [InlineData("""{ "log": { "access": "C:\\Windows\\win.ini" } }""")]
    [InlineData("""{ "log": { "error": 42 } }""")]
    [InlineData("""{ "log": "C:\\x.log" }""")]
    [InlineData("not json")]
    public void Config_with_foreign_log_path_is_rejected(string json)
    {
        Assert.False(TunSupervisor.IsValidConfig(json, LogPath));
    }

    [Theory]
    [InlineData("""{ "outbounds": [] }""")]
    [InlineData("""{ "log": { "access": "none", "error": "" } }""")]
    public void Config_without_log_files_is_valid(string json)
    {
        Assert.True(TunSupervisor.IsValidConfig(json, LogPath));
    }

    [Fact]
    public void Route_lines_accept_only_ipv4_pairs()
    {
        var routes = TunSupervisor.ParseRouteLines(
        [
            "1.2.3.4 192.168.0.1",
            "5.6.7.8   10.0.0.1",
            "1.2.3.4 On-link",
            "1.2.3.4 192.168.0.1 & calc",
            "::1 192.168.0.1",
            "host.example 192.168.0.1",
            string.Empty,
        ]);

        Assert.Equal(2, routes.Count);
        Assert.Equal(("1.2.3.4", "192.168.0.1"), routes[0]);
        Assert.Equal(("5.6.7.8", "10.0.0.1"), routes[1]);
    }
}
