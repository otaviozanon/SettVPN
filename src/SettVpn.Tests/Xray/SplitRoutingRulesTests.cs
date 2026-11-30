using SettVpn.Xray;

namespace SettVpn.Tests.Xray;

public sealed class SplitRoutingRulesTests
{
    [Fact]
    public void Splits_domains_and_ips_into_separate_rules()
    {
        var rules = SplitRoutingRules.Build(
            ["netflix.com", "1.2.3.4", "192.168.50.0/24", "geoip:cn", "# ignorar", string.Empty],
            includeLocalRanges: false);

        Assert.Equal(2, rules.Count);

        var domainRule = rules[0]!.AsObject();
        Assert.Equal("field", domainRule["type"]!.GetValue<string>());
        Assert.Equal("direct", domainRule["outboundTag"]!.GetValue<string>());
        Assert.Single(domainRule["domain"]!.AsArray());

        var ipRule = rules[1]!.AsObject();
        var ips = ipRule["ip"]!.AsArray().Select(node => node!.GetValue<string>()).ToArray();
        Assert.Contains("1.2.3.4", ips);
        Assert.Contains("192.168.50.0/24", ips);
        Assert.Contains("geoip:cn", ips);
    }

    [Fact]
    public void Includes_local_ranges_by_default()
    {
        var rules = SplitRoutingRules.Build([]);

        Assert.Single(rules);
        var ips = rules[0]!["ip"]!.AsArray().Select(node => node!.GetValue<string>()).ToArray();
        Assert.Contains("10.0.0.0/8", ips);
        Assert.Contains("192.168.0.0/16", ips);
        Assert.Contains("fc00::/7", ips);
        Assert.Contains("::1/128", ips);
    }

    [Fact]
    public void Lowercases_plain_domains_but_keeps_prefixed_entries()
    {
        var rules = SplitRoutingRules.Build(
            ["NETFLIX.COM", "domain:Example.COM", "ext:geoip.dat:cn"],
            includeLocalRanges: false);

        var domains = rules[0]!["domain"]!.AsArray().Select(node => node!.GetValue<string>()).ToArray();
        var ips = rules[1]!["ip"]!.AsArray().Select(node => node!.GetValue<string>()).ToArray();

        Assert.Contains("netflix.com", domains);
        Assert.Contains("domain:Example.COM", domains);
        Assert.Contains("ext:geoip.dat:cn", ips);
    }

    [Fact]
    public void Returns_no_rules_when_empty_and_local_ranges_disabled()
    {
        Assert.Empty(SplitRoutingRules.Build([], includeLocalRanges: false));
    }
}
