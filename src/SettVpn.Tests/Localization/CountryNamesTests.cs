using SettVpn.Application.Localization;

namespace SettVpn.Tests.Localization;

public sealed class CountryNamesTests
{
    [Theory]
    [InlineData("BR", "pt", "Brasil")]
    [InlineData("br", "pt", "Brasil")]
    [InlineData("US", "pt", "Estados Unidos")]
    [InlineData("XK", "pt", "Kosovo")]
    public void Translates_known_codes_to_portuguese(string code, string language, string expected)
    {
        Assert.Equal(expected, CountryNames.GetName(code, language));
    }

    [Fact]
    public void Uses_region_info_for_english()
    {
        Assert.Equal("Brazil", CountryNames.GetName("BR", "en"));
        Assert.Equal("United States", CountryNames.GetName("US", "en"));
    }

    [Theory]
    [InlineData("", "pt", "")]
    [InlineData(null, "en", "")]
    [InlineData("ZZ", "en", "ZZ")]
    [InlineData("ZZ", "pt", "ZZ")]
    public void Falls_back_to_the_code(string? code, string language, string expected)
    {
        Assert.Equal(expected, CountryNames.GetName(code, language));
    }

    [Theory]
    [InlineData("US_speednode_0123", "en", "US")]
    [InlineData("Germany-DE-1", "en", "DE")]
    [InlineData("BR-1 #2", "pt", "BR")]
    [InlineData("x-us", "en", "")]
    [InlineData("XX_foo", "en", "")]
    [InlineData("", "en", "")]
    public void Infers_code_from_server_name(string name, string language, string expected)
    {
        Assert.Equal(expected, CountryNames.GetCodeFromName(name, language));
    }
}
