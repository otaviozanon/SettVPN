using SettVpn.Infrastructure.Processes;
using SettVpn.Infrastructure.Windows.AutoStart;

namespace SettVpn.Tests.Windows;

public sealed class ScheduledTaskServiceTests
{
    private const string Exe = @"C:\Apps\SettVPN\SettVPN.exe";

    [Fact]
    public async Task Creates_reads_and_deletes_a_task()
    {
        var runner = new FakeRunner(Exe);
        var tasks = new ScheduledTaskService(runner);

        Assert.False(await tasks.ExistsAsync("SettVPN-test"));
        Assert.True(await tasks.CreateAsync("SettVPN-test", Exe));
        Assert.True(await tasks.ExistsAsync("SettVPN-test"));
        Assert.Equal(Exe, await tasks.GetCommandAsync("SettVPN-test"));

        Assert.True(await tasks.DeleteAsync("SettVPN-test"));
        Assert.False(await tasks.ExistsAsync("SettVPN-test"));
        Assert.Null(await tasks.GetCommandAsync("SettVPN-test"));
    }

    [Fact]
    public async Task Returns_null_command_when_task_does_not_exist()
    {
        var tasks = new ScheduledTaskService(new FakeRunner(Exe));

        Assert.Null(await tasks.GetCommandAsync("missing"));
    }

    [Fact]
    public async Task Returns_false_when_creation_fails()
    {
        var runner = new FakeRunner(Exe) { CreateSucceeds = false };
        var tasks = new ScheduledTaskService(runner);

        Assert.False(await tasks.CreateAsync("SettVPN-test", Exe));
    }

    private sealed class FakeRunner(string exe) : ICommandRunner
    {
        private bool _exists;

        public bool CreateSucceeds { get; init; } = true;

        public Task<CommandResult> RunAsync(string fileName, string arguments, CancellationToken cancellationToken)
        {
            if (arguments.Contains("/create", StringComparison.Ordinal))
            {
                if (CreateSucceeds)
                {
                    _exists = true;
                    return Task.FromResult(new CommandResult(0, string.Empty));
                }

                return Task.FromResult(new CommandResult(1, string.Empty));
            }

            if (arguments.Contains("/delete", StringComparison.Ordinal))
            {
                _exists = false;
                return Task.FromResult(new CommandResult(0, string.Empty));
            }

            if (arguments.Contains("/xml", StringComparison.Ordinal))
            {
                if (!_exists)
                {
                    return Task.FromResult(new CommandResult(1, string.Empty));
                }

                var xml = $"<Task><Actions><Exec><Command>\"{exe}\"</Command></Exec></Actions></Task>";
                return Task.FromResult(new CommandResult(0, xml));
            }

            if (arguments.Contains("/query", StringComparison.Ordinal))
            {
                return Task.FromResult(new CommandResult(_exists ? 0 : 1, string.Empty));
            }

            return Task.FromResult(new CommandResult(1, string.Empty));
        }
    }
}
