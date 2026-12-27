using System.IO;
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
        Assert.Equal([699L, 4102L, 1100687L], _tags.List().Single(t => t.Code == "racing").SteamTagIds.Order());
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

    [Fact]
    public void The_hours_arrive_without_touching_the_games_nor_what_the_user_did_with_the_tags()
    {
        var folder = Path.Combine(Path.GetTempPath(), "Ludus.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var old = new Database(Path.Combine(folder, "drawer.db"));
            var scripts = typeof(Database).Assembly.GetManifestResourceNames()
                .Where(n => n.EndsWith(".sql") && string.CompareOrdinal(n, "Ludus.Data.Migrations.011") < 0).Order(StringComparer.Ordinal);
            foreach (var name in scripts)
            {
                using var script = new StreamReader(typeof(Database).Assembly.GetManifestResourceStream(name)!);
                old.Execute(script.ReadToEnd());
                old.Execute("INSERT INTO schema_versions VALUES ($name, '2026-12-27T12:00:00.0000000')", ("$name", name["Ludus.Data.Migrations.".Length..]));
            }

            old.Execute(
                """
                UPDATE tags SET name = 'Mine' WHERE code = 'racing';
                INSERT INTO tag_steam_tags SELECT id, 21 FROM tags WHERE code = 'racing';
                INSERT INTO tags (id, name) VALUES (99, 'Driving');
                INSERT INTO tag_steam_tags VALUES (99, 1644);
                INSERT INTO games (id, platform_id, external_id, name, is_name_custom, launch_target, is_cover_custom, is_installed, is_hidden, is_nsfw, is_nsfw_decided, is_detected, is_favorite)
                    VALUES (7, 1, '10', 'Sifu', 0, 'steam://rungameid/10', 0, 1, 0, 0, 1, 1, 1);
                INSERT INTO game_tag_decisions (game_id, tag_id, is_on) VALUES (7, 99, 1);
                """);
            var before = new TagRepository(old).List();

            old.Migrate();

            var tags = new TagRepository(old);
            foreach (var tag in before)
            {
                var now = tags.Get(tag.Id)!;
                Assert.Equal((tag.Code, tag.Name), (now.Code, now.Name));
                Assert.Equal(tag.SteamTagIds.Where(id => tag.Code != "racing" || id != 1644), now.SteamTagIds);
            }

            Assert.Equal([new TagDecision(7, 99, true)], tags.Decisions());
            var game = Assert.Single(new GameRepository(old).List());
            Assert.Equal(("Sifu", true, 0L), (game.Name, game.IsFavorite, game.PlaySeconds));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(folder, recursive: true);
        }
    }
}
