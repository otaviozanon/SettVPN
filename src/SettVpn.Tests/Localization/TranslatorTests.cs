using SettVpn.Application.Localization;

namespace SettVpn.Tests.Localization;

public sealed class TranslatorTests
{
    [Fact]
    public void English_returns_the_key()
    {
        Assert.Equal("CONNECT", new Translator().Translate("CONNECT"));
    }

    [Fact]
    public void Portuguese_translates_known_keys_case_insensitively()
    {
        var translator = new Translator("pt");

        Assert.Equal("CONECTAR", translator.Translate("CONNECT"));
        Assert.Equal("CONECTAR", translator.Translate("connect"));
    }

    [Fact]
    public void Portuguese_returns_unknown_keys_unchanged()
    {
        Assert.Equal("not a known key", new Translator("pt").Translate("not a known key"));
    }

    [Fact]
    public void English_reverse_translates_portuguese_text()
    {
        Assert.Equal("CONNECT", new Translator("en").Translate("CONECTAR"));
    }

    [Fact]
    public void Format_strings_are_not_reverse_translated()
    {
        var translator = new Translator("pt");
        var portuguese = translator.Translate("Failed to start v2ray: {0}");
        Assert.Equal("Falha ao iniciar v2ray: {0}", portuguese);

        translator.Language = "en";
        Assert.Equal(portuguese, translator.Translate(portuguese));
    }

    [Fact]
    public void Invalid_language_falls_back_to_english()
    {
        var translator = new Translator("de");

        Assert.Equal("en", translator.Language);
        Assert.Equal("CONNECT", translator.Translate("CONNECT"));
    }

    [Fact]
    public void Empty_input_is_returned_as_empty()
    {
        var translator = new Translator("pt");

        Assert.Equal(string.Empty, translator.Translate(null));
        Assert.Equal(string.Empty, translator.Translate(string.Empty));
    }
}

