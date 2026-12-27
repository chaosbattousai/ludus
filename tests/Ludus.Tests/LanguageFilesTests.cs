using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Ludus.App;
using Ludus.Data.Localization;
using Ludus.Domain;

namespace Ludus.Tests;

public sealed class LanguageFilesTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly List<Exception> _errors = [];

    public void Dispose() => _temp.Dispose();

    private IReadOnlyList<Language> List() => new LanguageFiles(_temp.Path("languages"), _errors.Add).List();

    private void Write(string name, string text)
    {
        Directory.CreateDirectory(_temp.Path("languages"));
        File.WriteAllText(_temp.Path(@"languages\" + name), text);
    }

    [Fact]
    public void The_program_has_Spanish_and_English()
    {
        Assert.Subset(List().Select(l => (l.Code, l.Name)).ToHashSet(), new HashSet<(string, string)> { ("en", "English"), ("es", "Español") });
        Assert.Empty(_errors);
    }

    [Fact]
    public void Every_language_has_the_same_texts_with_the_same_values()
    {
        var languages = List();
        var english = languages.Single(l => l.Code == Languages.Fallback);
        Assert.NotEmpty(english.Texts);
        foreach (var language in languages)
        {
            Assert.Equal(english.Texts.Keys.Order(), language.Texts.Keys.Order());
            Assert.All(language.Texts, t => Assert.False(string.IsNullOrWhiteSpace(t.Value), t.Key));
            Assert.All(language.Texts, t => Assert.Equal(Values(english.Texts[t.Key]), Values(t.Value)));
        }

        static IEnumerable<string> Values(string text) => Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).Distinct().Order();
    }

    [Fact]
    public void The_texts_that_the_program_asks_for_are_the_ones_that_there_are()
    {
        var source = Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", "..", "src");
        var used = new[] { "*.cs", "*.xaml" }
            .SelectMany(pattern => Directory.EnumerateFiles(source, pattern, SearchOption.AllDirectories))
            .Where(f => !f.Contains(@"\obj\") && !f.Contains(@"\bin\"))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), """(?:Texts\.(?:Get|Format)\(\s*"|\{views:Text |TextExtension\.To\(")(?<key>[a-z_.]+)[}"]"""))
            .Select(m => m.Groups["key"].Value)
            .Append(LanguageFiles.NameKey)
            .Distinct()
            .Order();
        Assert.Equal(List().Single(l => l.Code == Languages.Fallback).Texts.Keys.Order(), used);
    }

    [Fact]
    public void A_file_of_the_user_is_one_more_language()
    {
        Write("xx-YY.json", """{ "language.name": "Português", "common.save": "Salvar" }""");
        var added = List().Single(l => l.Code == "xx-YY");
        Assert.Equal(("Português", "Salvar"), (added.Name, added.Texts["common.save"]));
    }

    [Fact]
    public void A_file_of_the_user_changes_only_the_texts_that_it_has()
    {
        Write("ES.json", """{ "common.save": "Grabar" }""");
        var spanish = List().Single(l => l.Code == "es");
        Assert.Equal(("Español", "Grabar", "Cancelar"), (spanish.Name, spanish.Texts["common.save"], spanish.Texts["common.cancel"]));
    }

    [Fact]
    public void A_language_without_name_is_called_by_its_code()
    {
        Write("xx.json", "{}");
        Assert.Equal("xx", List().Single(l => l.Code == "xx").Name);
    }

    [Theory]
    [InlineData("{ \"common.save\": ")]
    [InlineData("[1, 2]")]
    [InlineData("null")]
    [InlineData("{ \"common.save\": 5 }")]
    [InlineData("")]
    public void A_broken_file_is_logged_and_the_rest_still_work(string text)
    {
        var before = List().Select(l => l.Code).ToList();
        Write("xx.json", text);
        Assert.Equal(before, List().Select(l => l.Code));
        Assert.Single(_errors);
    }

    [Fact]
    public void A_file_that_is_not_UTF8_is_logged_too()
    {
        Write("xx.json", "");
        File.WriteAllBytes(_temp.Path(@"languages\xx.json"), [.. "{ \"common.save\": \"Enregistr"u8, 0xE9, .. "\" }"u8]);
        Assert.DoesNotContain(List(), l => l.Code == "xx");
        Assert.Single(_errors);
    }

    [Theory]
    [InlineData("xx.json")]
    [InlineData("es.json")]
    public void A_text_that_is_null_is_like_one_that_is_missing(string file)
    {
        Write(file, """{ "common.save": null, "common.cancel": "X" }""");
        var language = List().Single(l => l.Code == Path.GetFileNameWithoutExtension(file));
        var english = List().Single(l => l.Code == Languages.Fallback);
        var texts = new TextCatalog();
        texts.Use(language, english);
        Assert.Equal((file == "es.json" ? "Guardar" : "Save", "X"), (texts.Get("common.save"), texts.Get("common.cancel")));
    }

    [Fact]
    public void The_log_says_which_file_is_wrong_and_where()
    {
        Write("xx.json", "{\n  \"common.save\": \"A\"\n  \"common.cancel\": \"B\"\n}");
        var log = _temp.Path("app.log");
        new LanguageFiles(_temp.Path("languages"), new ErrorLog(log).Write).List();
        Assert.Contains("xx.json, line 3", File.ReadAllText(log));
    }

    private static string ThisFile([CallerFilePath] string path = "") => path;
}
