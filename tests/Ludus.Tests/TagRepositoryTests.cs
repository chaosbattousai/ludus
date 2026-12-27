using Ludus.Data;
using Ludus.Domain;
using Microsoft.Data.Sqlite;

namespace Ludus.Tests;

public sealed class TagRepositoryTests : IDisposable
{
    private static readonly DateTime Asked = new(2026, 12, 27, 10, 11, 12);
    private readonly TempDatabase _temp = new();
    private readonly TagRepository _tags;
    private readonly GameRepository _games;

    public TagRepositoryTests()
    {
        _tags = new TagRepository(_temp.Database);
        _games = new GameRepository(_temp.Database);
    }

    public void Dispose() => _temp.Dispose();

    private long AddGame(string name) => _games.Add(Make.ManualGame(0, name));

    [Fact]
    public void The_seed_has_its_names()
    {
        var titles = _tags.List().Select(t => t.Title).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(
            new[]
            {
                "Acción", "Aventura", "Carreras", "Cooperativo", "Deportes", "Disparos", "Estrategia", "Lucha", "Multijugador", "Mundo abierto",
                "Plataformas", "Puzles", "RTS", "Ritmo", "Roguelike", "Rol", "Sigilo", "Simulación", "Supervivencia", "Terror"
            }.Order(StringComparer.Ordinal),
            titles);
        Assert.All(_tags.List(), t => Assert.NotEmpty(t.SteamTagIds));
        Assert.Equal([699L, 1644L, 4102L, 1100687L], _tags.List().Single(t => t.Code == "racing").SteamTagIds.Order());
    }

    [Theory]
    [InlineData("racing", "Racing")]
    [InlineData("rpg", "RPG")]
    [InlineData("coop", "Co-op")]
    [InlineData("shooter", "Shooter")]
    [InlineData("puzzle", "Puzzle")]
    [InlineData("open_world", "Open world")]
    [InlineData("platformer", "Platformer")]
    public void The_texts_of_the_seed_in_English(string code, string name)
    {
        var english = new Ludus.Data.Localization.LanguageFiles("", ex => throw ex).List().Single(l => l.Code == "en");
        Assert.Equal(name, english.Texts["tags." + code]);
    }

    [Fact]
    public void A_tag_makes_the_round_trip_with_what_feeds_it()
    {
        var id = _tags.Add(new Tag(0, null, "Pendientes", [19, 21]));
        Assert.Equal((null, "Pendientes"), (_tags.Get(id)!.Code, _tags.Get(id)!.Name));
        Assert.Equal([19L, 21L], _tags.Get(id)!.SteamTagIds);

        _tags.Update(new Tag(id, null, "Luego", [21, 9]));
        Assert.Equal("Luego", _tags.Get(id)!.Name);
        Assert.Equal([9L, 21L], _tags.Get(id)!.SteamTagIds.Order());

        _tags.Delete(id);
        Assert.Null(_tags.Get(id));
    }

    [Fact]
    public void A_repeated_name_is_refused_and_leaves_nothing_behind()
    {
        _tags.Add(new Tag(0, null, "Pendientes", []));
        var count = _tags.List().Count;
        Assert.Throws<SqliteException>(() => _tags.Add(new Tag(0, null, "PENDIENTES", [19])));
        Assert.Equal(count, _tags.List().Count);
    }

    [Fact]
    public void What_Steam_says_replaces_what_it_said_and_not_the_decisions()
    {
        var game = AddGame("One");
        var tag = _tags.List()[0].Id;
        _tags.Decide(new TagDecision(game, tag, true));
        _tags.Decide(new TagDecision(game, tag, false));
        _tags.SaveSteamTags(new GameSteamTags(game, Asked, [21, 19]));
        _tags.SaveSteamTags(new GameSteamTags(game, Asked.AddDays(1), [19, 9, 21]));

        var saved = Assert.Single(_tags.SteamTagsOfGames());
        Assert.Equal((game, Asked.AddDays(1)), (saved.GameId, saved.AskedAt));
        Assert.Equal([19L, 9L, 21L], saved.SteamTagIds);
        Assert.Equal([new TagDecision(game, tag, false)], _tags.Decisions());
    }

    [Fact]
    public void A_game_that_got_no_tags_was_asked_anyway()
    {
        var game = AddGame("One");
        _tags.SaveSteamTags(new GameSteamTags(game, Asked, []));
        Assert.Empty(Assert.Single(_tags.SteamTagsOfGames()).SteamTagIds);
    }

    [Fact]
    public void Nothing_is_saved_for_a_game_that_is_gone()
    {
        _tags.SaveSteamTags(new GameSteamTags(99, Asked, [19]));
        _tags.Decide(new TagDecision(99, _tags.List()[0].Id, true));
        Assert.Empty(_tags.SteamTagsOfGames());
        Assert.Empty(_tags.Decisions());
    }

    [Fact]
    public void Deleting_a_game_or_a_tag_leaves_the_other()
    {
        var (one, two) = (AddGame("One"), AddGame("Two"));
        var (first, second) = (_tags.List()[0].Id, _tags.List()[1].Id);
        foreach (var game in new[] { one, two })
        {
            _tags.SaveSteamTags(new GameSteamTags(game, Asked, [19]));
            _tags.Decide(new TagDecision(game, first, true));
            _tags.Decide(new TagDecision(game, second, true));
        }

        _games.Delete(one);
        _tags.Delete(first);

        Assert.Equal([two], _games.List().Select(g => g.Id));
        Assert.Equal([new TagDecision(two, second, true)], _tags.Decisions());
        Assert.Equal([two], _tags.SteamTagsOfGames().Select(t => t.GameId));
    }

    [Fact]
    public void The_names_of_Steam_are_kept_by_language()
    {
        Assert.Empty(_tags.SteamTags("spanish"));
        _tags.SaveSteamTags("spanish", [new(19, "Accion"), new(1, "Vieja")]);
        _tags.SaveSteamTags("english", [new(19, "Action")]);
        _tags.SaveSteamTags("spanish", [new(19, "Acción"), new(21, "Aventura d'1")]);
        Assert.Equal([new SteamTag(19, "Acción"), new SteamTag(21, "Aventura d'1")], _tags.SteamTags("spanish").OrderBy(t => t.Id));
        Assert.Equal([new SteamTag(19, "Action")], _tags.SteamTags("english"));
    }

    [Fact]
    public void The_limit_is_10_and_is_remembered()
    {
        var settings = new SettingsRepository(_temp.Database);
        Assert.Equal((10, 10), (settings.Get().SteamTagLimit, settings.GetDefaults().SteamTagLimit));
        settings.Save(settings.Get() with { SteamTagLimit = 4 });
        Assert.Equal((4, 10), (settings.Get().SteamTagLimit, settings.GetDefaults().SteamTagLimit));
    }
}
