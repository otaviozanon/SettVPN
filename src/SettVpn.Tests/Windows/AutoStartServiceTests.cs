using Microsoft.Win32;
using SettVpn.Infrastructure.Windows.AutoStart;

namespace SettVpn.Tests.Windows;

public sealed class AutoStartServiceTests : IDisposable
{
    private readonly string _rootKey = $@"Software\SettVPN\Tests\{Guid.NewGuid():N}";
    private readonly string _runKeyPath;
    private readonly AutoStartService _service;

    public AutoStartServiceTests()
    {
        _runKeyPath = _rootKey + @"\Run";
        _service = new AutoStartService(_runKeyPath);
    }

    [Fact]
    public void Enables_and_disables_the_run_entry()
    {
        var exe = @"C:\Apps\SettVPN\SettVPN.exe";

        Assert.False(_service.IsEnabled(exe));
        Assert.True(_service.SetEnabled(true, exe));
        Assert.True(_service.IsEnabled(exe));

        using (var key = Registry.CurrentUser.OpenSubKey(_runKeyPath))
        {
            Assert.Equal($"\"{exe}\"", key?.GetValue("SettVPN"));
        }

        Assert.True(_service.SetEnabled(false, exe));
        Assert.False(_service.IsEnabled(exe));
    }

    [Fact]
    public void Detects_a_stale_path_as_disabled()
    {
        Assert.True(_service.SetEnabled(true, @"C:\Old\SettVPN.exe"));

        Assert.False(_service.IsEnabled(@"C:\New\SettVPN.exe"));
    }

    [Fact]
    public void Handles_missing_executable()
    {
        Assert.False(_service.SetEnabled(true, null));
        Assert.False(_service.IsEnabled(null));
    }

    [Fact]
    public void Disabling_when_absent_is_safe()
    {
        Assert.True(_service.SetEnabled(false, @"C:\Apps\SettVPN.exe"));
    }

    [Fact]
    public async Task Scheduled_task_is_preferred_over_the_run_key()
    {
        const string exe = @"C:\Apps\SettVPN\SettVPN.exe";
        var runner = new FakeRunner(exe);
        var service = new AutoStartService(_runKeyPath, new ScheduledTaskService(runner));

        Assert.True(await service.SetEnabledAsync(true, exe));
        Assert.True(await service.IsEnabledAsync(exe));
        Assert.False(service.IsEnabled(exe));

        Assert.True(await service.SetEnabledAsync(false, exe));
        Assert.False(await service.IsEnabledAsync(exe));
        Assert.False(service.IsEnabled(exe));
    }

    [Fact]
    public async Task Falls_back_to_the_run_key_when_task_creation_fails()
    {
        const string exe = @"C:\Apps\SettVPN\SettVPN.exe";
        var runner = new FakeRunner(exe) { CreateSucceeds = false };
        var service = new AutoStartService(_runKeyPath, new ScheduledTaskService(runner));

        Assert.True(await service.SetEnabledAsync(true, exe));
        Assert.True(service.IsEnabled(exe));
    }

    private sealed class FakeRunner(string exe) : SettVpn.Infrastructure.Processes.ICommandRunner
    {
        private bool _exists;

        public bool CreateSucceeds { get; init; } = true;

        public Task<SettVpn.Infrastructure.Processes.CommandResult> RunAsync(
            string fileName,
            string arguments,
            CancellationToken cancellationToken)
        {
            if (arguments.Contains("/create", StringComparison.Ordinal))
            {
                if (CreateSucceeds)
                {
                    _exists = true;
                    return Task.FromResult(new SettVpn.Infrastructure.Processes.CommandResult(0, string.Empty));
                }

                return Task.FromResult(new SettVpn.Infrastructure.Processes.CommandResult(1, string.Empty));
            }

            if (arguments.Contains("/delete", StringComparison.Ordinal))
            {
                _exists = false;
                return Task.FromResult(new SettVpn.Infrastructure.Processes.CommandResult(0, string.Empty));
            }

            if (arguments.Contains("/xml", StringComparison.Ordinal))
            {
                var xml = _exists
                    ? $"<Task><Actions><Exec><Command>\"{exe}\"</Command></Exec></Actions></Task>"
                    : string.Empty;
                return Task.FromResult(new SettVpn.Infrastructure.Processes.CommandResult(_exists ? 0 : 1, xml));
            }

            if (arguments.Contains("/query", StringComparison.Ordinal))
            {
                return Task.FromResult(new SettVpn.Infrastructure.Processes.CommandResult(_exists ? 0 : 1, string.Empty));
            }

            return Task.FromResult(new SettVpn.Infrastructure.Processes.CommandResult(1, string.Empty));
        }
    }

    public void Dispose()
    {
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(_rootKey, throwOnMissingSubKey: false);
            using var parent = Registry.CurrentUser.OpenSubKey(@"Software\SettVPN");
            if (parent is { SubKeyCount: 0, ValueCount: 0 })
            {
                Registry.CurrentUser.DeleteSubKey(@"Software\SettVPN");
            }
        }
        catch (Exception)
        {
            // Best-effort cleanup.
        }
    }
}

