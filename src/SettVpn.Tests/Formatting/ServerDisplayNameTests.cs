using SettVpn.Domain.Formatting;

namespace SettVpn.Tests.Formatting;

public sealed class ServerDisplayNameTests
{
    [Fact]
    public void Keeps_short_names()
    {
        Assert.Equal("curto", ServerDisplayName.Shorten("curto"));
        Assert.Equal(string.Empty, ServerDisplayName.Shorten(string.Empty));
        Assert.Equal(string.Empty, ServerDisplayName.Shorten(null));
    }

    [Fact]
    public void Truncates_long_names_with_ellipsis()
    {
        var shortened = ServerDisplayName.Shorten(new string('x', 40));

        Assert.True(shortened.Length <= 26);
        Assert.EndsWith("...", shortened);
    }

    [Fact]
    public void Removes_emoji_and_flags()
    {
        Assert.Equal("Fast 1", ServerDisplayName.Shorten("\u26A1 Fast 1"));

        var flag = char.ConvertFromUtf32(0x1F1E7) + char.ConvertFromUtf32(0x1F1F7) + " BR-1 #2";
        Assert.Equal("BR-1 #2", ServerDisplayName.Shorten(flag));
    }

    [Fact]
    public void Removes_provider_suffix_and_trailing_separators()
    {
        var provider = "\u7F8E\u56FD2@ripaojiedian";
        Assert.Equal("\u7F8E\u56FD2", ServerDisplayName.Shorten(provider));

        var separator = "\u9999\u6E2F4|@provedor";
        Assert.Equal("\u9999\u6E2F4", ServerDisplayName.Shorten(separator));
    }

    [Fact]
    public void Falls_back_to_bracketed_host_when_only_protocol_remains()
    {
        Assert.Equal("host.example", ServerDisplayName.Shorten("[host.example] trojan-"));
    }
}
