using Ludus.Domain;

namespace Ludus.Tests;

public class LanguageTests
{
    private static readonly Language
        English = new("en", "English", new Dictionary<string, string> { ["save"] = "Save", ["wait"] = "Wait {0} s", ["only"] = "Only here" }),
        Spanish = new("es", "Español", new Dictionary<string, string> { ["save"] = "Guardar", ["wait"] = "Espera {0} s" }),
        Brazilian = new("pt-BR", "Português", new Dictionary<string, string>());

    private readonly TextCatalog _texts = new();

    [Theory]
    [InlineData(null, "es-EC", "es")]
    [InlineData(null, "es", "es")]
    [InlineData(null, "ES-ec", "es")]
    [InlineData(null, "pt-BR", "pt-BR")]
    [InlineData(null, "pt-PT", "pt-BR")]
    [InlineData(null, "fr-FR", "en")]
    [InlineData(null, "", "en")]
    [InlineData("en", "es-EC", "en")]
    [InlineData("pt-br", "es-EC", "pt-BR")]
    [InlineData("fr", "es-EC", "es")]
    public void The_one_chosen_wins_then_the_one_of_Windows_then_English(string? saved, string windows, string expected) =>
        Assert.Equal(expected, Languages.Choose([Brazilian, English, Spanish], saved, windows).Code);

    [Theory]
    [InlineData("en-US", "en")]
    [InlineData("en-GB", "en-GB")]
    public void The_language_without_country_goes_before_the_one_of_another_country(string windows, string expected)
    {
        var british = new Language("en-GB", "British English", new Dictionary<string, string>());
        Assert.Equal(expected, Languages.Choose([british, English, Spanish], null, windows).Code);
    }

    [Fact]
    public void A_text_is_in_the_language_in_use_and_what_it_lacks_in_English()
    {
        _texts.Use(Spanish, English);
        Assert.Equal("Guardar", _texts.Get("save"));
        Assert.Equal("Espera 5 s", _texts.Format("wait", 5));
        Assert.Equal("Only here", _texts.Get("only"));
    }

    [Fact]
    public void A_key_that_nobody_has_is_shown_as_it_is()
    {
        Assert.Equal("save", _texts.Get("save"));
        _texts.Use(Spanish, English);
        Assert.Equal("nothing", _texts.Get("nothing"));
        Assert.Equal("nothing", _texts.Format("nothing", 1));
    }

    [Theory]
    [InlineData("Espera {0")]
    [InlineData("Espera {7} s")]
    public void A_text_that_was_badly_translated_does_not_break_the_program(string bad)
    {
        _texts.Use(new Language("es", "Español", new Dictionary<string, string> { ["wait"] = bad }), English);
        Assert.Equal("Wait 5 s", _texts.Format("wait", 5));
    }

    [Fact]
    public void Changing_the_language_is_announced_when_the_new_texts_are_ready()
    {
        var seen = "";
        _texts.Use(English, English);
        _texts.Changed += () => seen = _texts.Get("save");
        _texts.Use(Spanish, English);
        Assert.Equal("Guardar", seen);
    }
}
