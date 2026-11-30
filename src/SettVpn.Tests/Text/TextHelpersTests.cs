using SettVpn.Protocols.Text;

namespace SettVpn.Tests.Text;

public sealed class Base64TextTests
{
    [Fact]
    public void Decodes_standard_base64()
    {
        Assert.Equal("aes-256-gcm:password123", Base64Text.Decode("YWVzLTI1Ni1nY206cGFzc3dvcmQxMjM="));
    }

    [Fact]
    public void Decodes_url_safe_base64_without_padding()
    {
        Assert.Equal("chacha20-ietf-poly1305:pass", Base64Text.Decode("Y2hhY2hhMjAtaWV0Zi1wb2x5MTMwNTpwYXNz"));
    }

    [Fact]
    public void Returns_null_for_invalid_input()
    {
        Assert.Null(Base64Text.Decode("!!!not-base64!!!"));
        Assert.Null(Base64Text.Decode(string.Empty));
        Assert.Null(Base64Text.Decode(null));
    }
}

public sealed class UrlTextTests
{
    [Fact]
    public void Unescapes_percent_encoded_text()
    {
        Assert.Equal("a b", UrlText.Unescape("a%20b"));
    }

    [Fact]
    public void Returns_original_when_malformed()
    {
        Assert.Equal("%E0%A4%A", UrlText.Unescape("%E0%A4%A"));
    }
}

public sealed class HostTextTests
{
    [Fact]
    public void Unwraps_bracketed_ipv6()
    {
        Assert.Equal("2001:db8::1", HostSyntax.Unwrap("[2001:db8::1]"));
        Assert.Equal("example.com", HostSyntax.Unwrap("example.com"));
    }

    [Fact]
    public void Splits_host_and_port()
    {
        Assert.True(HostEndpointParser.TryParse("example.com:443", out var plain));
        Assert.Equal("example.com", plain.Host);
        Assert.Equal(443, plain.Port);

        Assert.True(HostEndpointParser.TryParse("[2001:db8::1]:8443", out var ipv6));
        Assert.Equal("2001:db8::1", ipv6.Host);
        Assert.Equal(8443, ipv6.Port);
    }

    [Fact]
    public void Rejects_endpoints_without_valid_port()
    {
        Assert.False(HostEndpointParser.TryParse("example.com", out _));
        Assert.False(HostEndpointParser.TryParse("example.com:99999999999", out _));
    }
}
