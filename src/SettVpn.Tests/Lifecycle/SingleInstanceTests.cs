using SettVpn.Ui.Lifecycle;

namespace SettVpn.Tests.Lifecycle;

public sealed class SingleInstanceTests
{
    [Fact]
    public void Second_instance_is_rejected_and_signals_the_first()
    {
        var suffix = Guid.NewGuid().ToString("N");
        using var first = new SingleInstance($"SettVPN-test-{suffix}", $"SettVPN-test-event-{suffix}");
        Assert.True(first.IsFirstInstance);

        using var second = new SingleInstance($"SettVPN-test-{suffix}", $"SettVPN-test-event-{suffix}");
        Assert.False(second.IsFirstInstance);
    }

    [Fact]
    public void Activation_listener_fires_for_the_first_instance()
    {
        var suffix = Guid.NewGuid().ToString("N");
        using var first = new SingleInstance($"SettVPN-test-{suffix}", $"SettVPN-test-event-{suffix}");
        using var activated = new ManualResetEventSlim(false);
        first.ListenForActivation(() => activated.Set());

        using var second = new SingleInstance($"SettVPN-test-{suffix}", $"SettVPN-test-event-{suffix}");

        Assert.True(activated.Wait(TimeSpan.FromSeconds(2)));
    }
}
