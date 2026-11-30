using SettVpn.Application.Status;
using SettVpn.Infrastructure.Logging;

namespace SettVpn.Tests.Logging;

public sealed class AppLogTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"settvpn-log-{Guid.NewGuid():N}");

    [Fact]
    public void Appends_level_and_message_and_creates_directory()
    {
        var path = Path.Combine(_directory, "nested", "settvpn.log");
        var log = new AppLog(path);

        log.Write("first", StatusLevel.Info);
        log.Write("second", StatusLevel.Warn);

        var lines = File.ReadAllLines(path);
        Assert.Equal(2, lines.Length);
        Assert.Matches(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2} \[INFO\] first$", lines[0]);
        Assert.Matches(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2} \[WARN\] second$", lines[1]);
    }

    [Fact]
    public void Never_throws_on_invalid_path()
    {
        var path = Path.Combine(_directory, "settvpn.log");
        Directory.CreateDirectory(path);
        var log = new AppLog(path);

        log.Write("should not throw", StatusLevel.Error);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
