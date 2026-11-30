using SettVpn.Infrastructure.Windows.Tun;

namespace SettVpn.Tests.Windows;

public sealed class TunReadinessProbeTests
{
    [Fact]
    public void Ready_when_wintun_adapter_carries_the_default_route()
    {
        var probe = new TunReadinessProbe(
            () => [new WintunAdapter("Wintun Userspace Tunnel", ["10.0.0.2"])],
            () => """
                 IPv4 Route Table
                 Destination     Netmask          Gateway       Interface  Metric
                 0.0.0.0         0.0.0.0          0.0.0.0       10.0.0.2     25
                """);

        Assert.True(probe.IsReady());
    }

    [Fact]
    public void Not_ready_when_the_default_route_uses_another_interface()
    {
        var probe = new TunReadinessProbe(
            () => [new WintunAdapter("Wintun", ["10.0.0.2"])],
            () => "0.0.0.0 0.0.0.0 0.0.0.0 192.168.1.10 25");

        Assert.False(probe.IsReady());
    }

    [Fact]
    public void Not_ready_without_adapter_or_addresses()
    {
        Assert.False(new TunReadinessProbe(
            () => [],
            () => "0.0.0.0 0.0.0.0 0.0.0.0 10.0.0.2 25").IsReady());

        Assert.False(new TunReadinessProbe(
            () => [new WintunAdapter("Wintun", [])],
            () => "0.0.0.0 0.0.0.0 0.0.0.0 10.0.0.2 25").IsReady());
    }

    [Fact]
    public void Recognizes_wintun_and_xray_adapter_descriptions()
    {
        Assert.True(TunReadinessProbe.IsTunAdapter("Wintun Userspace Tunnel"));
        Assert.True(TunReadinessProbe.IsTunAdapter("Xray Tunnel"));
        Assert.False(TunReadinessProbe.IsTunAdapter("Realtek PCIe GbE Family Controller"));
    }

    [Fact]
    public void Not_ready_on_route_reader_failure()
    {
        var probe = new TunReadinessProbe(
            () => [new WintunAdapter("Wintun", ["10.0.0.2"])],
            () => throw new InvalidOperationException("route failed"));

        Assert.False(probe.IsReady());
    }
}
