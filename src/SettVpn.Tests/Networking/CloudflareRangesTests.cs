using SettVpn.Protocols.Networking;

namespace SettVpn.Tests.Networking;

public sealed class CloudflareRangesTests
{
    [Theory]
    [InlineData("104.16.5.6")]
    [InlineData("104.31.255.255")]
    [InlineData("172.64.1.1")]
    [InlineData("172.71.1.1")]
    [InlineData("162.158.1.1")]
    [InlineData("162.159.1.1")]
    [InlineData("173.245.1.1")]
    [InlineData("141.101.1.1")]
    [InlineData("188.114.1.1")]
    [InlineData("190.93.1.1")]
    [InlineData("197.234.1.1")]
    [InlineData("198.41.1.1")]
    public void Matches_cloudflare_ranges(string ip)
    {
        Assert.True(CloudflareRanges.Matches(ip));
    }

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("1.2.3.4")]
    [InlineData("104.32.0.1")]
    [InlineData("172.72.0.1")]
    [InlineData("2001:db8::1")]
    [InlineData("not-an-ip")]
    [InlineData(null)]
    public void Rejects_non_cloudflare_addresses(string? ip)
    {
        Assert.False(CloudflareRanges.Matches(ip));
    }
}
