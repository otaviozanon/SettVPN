using SettVpn.Infrastructure.Xray;

namespace SettVpn.Tests.Xray;

public sealed class XrayLogReaderTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"settvpn-xraylog-{Guid.NewGuid():N}");
    private readonly string _path;

    public XrayLogReaderTests()
    {
        Directory.CreateDirectory(_directory);
        _path = Path.Combine(_directory, "xray.log");
    }

    [Fact]
    public void Extracts_reasons_without_raw_log_noise()
    {
        File.WriteAllLines(_path,
        [
            "2026/08/19 10:26:00.1 [Info] [1] proxy/socks: TCP Connect request to tcp:example.com:443",
            "2026/08/19 10:26:00.2 [Info] [1] proxy/vless/outbound: tunneling request to tcp:example.com:443 via 104.16.174.46:443",
            "2026/08/19 10:26:01.3 [Info] [1] transport/internet: failed to dial to (ws://104.16.104.151/): 409 Conflict > websocket: bad handshake",
            "2026/08/19 10:26:02.4 [Info] [1] proxy/trojan: connection ends > websocket: close 1006 (abnormal closure): unexpected EOF",
            "2026/08/19 10:26:03.5 [Info] [1] app/proxyman: failed to process outbound traffic > read tcp: forcibly closed",
        ]);

        var tail = XrayLogReader.ReadTail(_path);

        Assert.Contains("409 Conflict", tail);
        Assert.Contains("bad handshake", tail);
        Assert.Contains("unexpected EOF", tail);
        Assert.Contains("forcibly closed", tail);
        Assert.DoesNotContain("tunneling request", tail);
        Assert.DoesNotContain("\n", tail);
    }

    [Fact]
    public void Falls_back_to_the_last_error_line()
    {
        File.WriteAllText(_path, "2026/08/19 10:27:00.0 [Error] failed to create TUN interface: code 5\n");

        Assert.Equal("failed to create TUN interface: code 5", XrayLogReader.ReadTail(_path));
    }

    [Fact]
    public void Deduplicates_repeated_reasons()
    {
        File.WriteAllLines(_path,
        [
            "a 409 Conflict b",
            "c 409 Conflict d",
        ]);

        var tail = XrayLogReader.ReadTail(_path);

        Assert.Equal(1, CountOccurrences(tail, "409 Conflict"));
    }

    [Fact]
    public void Truncates_long_reason_lists()
    {
        var statuses = new[]
        {
            "409 Conflict",
            "404 Not Found",
            "400 Bad Request",
            "502 Bad Gateway",
            "301 Moved Permanently",
            "308 Moved Temporarily",
            "403 Forbidden",
            "401 Unauthorized",
            "503 Service Unavailable",
            "500 Internal Server Error",
            "504 Gateway Timeout",
            "429 Too Many Requests",
        };
        File.WriteAllLines(_path, statuses.Select(status => $"x {status} y"));

        var tail = XrayLogReader.ReadTail(_path);

        Assert.EndsWith("...", tail);
        Assert.True(tail.Length <= 163);
    }

    [Fact]
    public void Returns_empty_for_missing_or_empty_log()
    {
        Assert.Equal(string.Empty, XrayLogReader.ReadTail(_path));
        Assert.Equal(string.Empty, XrayLogReader.ReadTail(null));
        Assert.Equal(string.Empty, XrayLogReader.FailReasonSuffix(_path));
    }

    [Fact]
    public void Fail_reason_has_the_separator_prefix()
    {
        File.WriteAllText(_path, "x connection refused y\n");

        Assert.StartsWith(" | ", XrayLogReader.FailReasonSuffix(_path));
    }

    private static int CountOccurrences(string text, string needle)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }

        return count;
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
