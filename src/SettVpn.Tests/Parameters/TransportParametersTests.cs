using SettVpn.Protocols.Parameters;

namespace SettVpn.Tests.Parameters;

public sealed class TransportParametersTests
{
    [Fact]
    public void Parses_pairs()
    {
        var parameters = TransportParameters.Parse("security=tls&type=ws&sni=example.com");

        Assert.Equal("tls", parameters.Get("security"));
        Assert.Equal("ws", parameters.Get("type"));
        Assert.Equal("example.com", parameters.Get("sni"));
        Assert.Equal("tcp", parameters.Get("missing", "tcp"));
    }

    [Fact]
    public void Is_case_insensitive_like_a_powershell_hashtable()
    {
        var parameters = TransportParameters.Parse("Security=TLS");

        Assert.Equal("TLS", parameters.Get("security"));
    }

    [Fact]
    public void Skips_pairs_with_empty_values()
    {
        var parameters = TransportParameters.Parse("a=&b=1&&c=2");

        Assert.False(parameters.ContainsKey("a"));
        Assert.Equal("1", parameters.Get("b"));
        Assert.Equal("2", parameters.Get("c"));
    }

    [Fact]
    public void Unescapes_values_and_keeps_last_duplicate()
    {
        var parameters = TransportParameters.Parse("sni=a%20b&sni=last");

        Assert.Equal("last", parameters.Get("sni"));
        Assert.Equal("a b", TransportParameters.Parse("sni=a%20b").Get("sni"));
    }

    [Fact]
    public void Empty_input_produces_empty_dictionary()
    {
        Assert.Empty(TransportParameters.Parse(string.Empty));
        Assert.Empty(TransportParameters.Parse(null));
    }
}
