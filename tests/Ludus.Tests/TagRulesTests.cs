using Ludus.Domain;

namespace Ludus.Tests;

public class TagRulesTests
{
    private static readonly DateTime Asked = new(2026, 12, 27);
    private static readonly Tag Racing = new(1, "racing", "", [699, 1644]);
    private static readonly Tag Action = new(2, "action", "", [19]);
    private static readonly Tag Mine = new(3, null, "Pendientes", []);

    private static IReadOnlySet<long> Of(long game, IReadOnlyList<GameSteamTags> steam, IReadOnlyList<TagDecision> decisions, int limit = 10) =>
        TagRules.OfGames([Racing, Action, Mine], steam, decisions, limit).GetValueOrDefault(game) ?? new HashSet<long>();

    private static GameSteamTags Steam(long game, params long[] ids) => new(game, Asked, ids);

    [Theory]
    [InlineData(699)]
    [InlineData(1644)]
    public void Any_of_the_ones_of_Steam_that_feed_a_tag_puts_it(long steamTag) => Assert.Equal([1L], Of(10, [Steam(10, steamTag)], []));

    [Fact]
    public void Two_that_feed_the_same_tag_put_it_once() => Assert.Equal([1L], Of(10, [Steam(10, 699, 1644)], []));

    [Fact]
    public void Only_the_first_ones_of_Steam_count()
    {
        Assert.Equal([1L], Of(10, [Steam(10, 699, 5, 19)], [], limit: 2));
        Assert.Equal([1L, 2L], Of(10, [Steam(10, 699, 5, 19)], [], limit: 3).Order());
    }

    [Fact]
    public void What_the_user_decides_wins()
    {
        Assert.Equal([2L, 3L], Of(10, [Steam(10, 699, 19)], [new(10, 1, false), new(10, 3, true)]).Order());
        Assert.Equal([1L], Of(10, [], [new(10, 1, true)]));
    }

    [Fact]
    public void A_decision_is_only_for_its_game() => Assert.Equal([1L], Of(11, [Steam(11, 699)], [new(10, 1, false)]));

    [Fact]
    public void A_game_without_tags_is_absent() =>
        Assert.Empty(TagRules.OfGames([Racing], [Steam(10, 5), Steam(11, 699)], [new(11, 1, false)], 10));

    private static IEnumerable<long> Visible(bool isUnlocked, IReadOnlyList<Game> games, params (long Game, long Tag)[] on) => TagRules.Visible(
        [Racing, Action, Mine],
        TagRules.OfGames([Racing, Action, Mine], [], [.. on.Select(o => new TagDecision(o.Game, o.Tag, true))], 10),
        games, isUnlocked).Select(t => t.Id);

    [Fact]
    public void They_go_by_title() => Assert.Equal([2L, 1L, 3L], Visible(false, []));

    [Fact]
    public void An_own_tag_that_only_NSFW_games_have_is_not_seen_while_locked()
    {
        var games = new[] { Make.SteamGame(10, "Adult", nsfw: true) with { IsNsfwDecided = true }, Make.SteamGame(11, "New") };
        Assert.Equal([2L, 1L], Visible(false, games, (10, 3)));
        Assert.Equal([2L, 1L, 3L], Visible(true, games, (10, 3)));
        // It waits for the answer of the store, so it may be one.
        Assert.Equal([2L, 1L], Visible(false, games, (11, 3)));
    }

    [Fact]
    public void An_own_tag_that_another_game_has_too_is_seen()
    {
        var games = new[] { Make.SteamGame(10, "Adult", nsfw: true), Make.SteamGame(11, "Plain") with { IsNsfwDecided = true } };
        Assert.Equal([2L, 1L, 3L], Visible(false, games, (10, 3), (11, 3)));
    }

    [Fact]
    public void A_tag_of_the_program_is_always_seen()
    {
        var games = new[] { Make.SteamGame(10, "Adult", nsfw: true) };
        Assert.Contains(1L, Visible(false, games, (10, 1)));
    }

    [Fact]
    public void A_tag_of_the_program_that_the_user_renamed_is_one_of_the_user()
    {
        var games = new[] { Make.SteamGame(10, "Adult", nsfw: true) };
        var ofGames = TagRules.OfGames([Racing], [], [new(10, 1, true)], 10);
        Assert.Empty(TagRules.Visible([Racing with { Name = "Mine" }], ofGames, games, false));
    }

    [Fact]
    public void The_program_names_its_tags_until_the_user_does()
    {
        Assert.Equal("Carreras", Racing.Title);
        Assert.Equal("Autos", (Racing with { Name = "Autos" }).Title);
        Assert.Equal("Pendientes", Mine.Title);
    }

    [Theory]
    [InlineData("", null, "Falta el nombre.")]
    [InlineData("pendientes", null, "Esa etiqueta ya está.")]
    [InlineData("CARRERAS", null, "Esa etiqueta ya está.")]
    [InlineData("Pendientes", 3L, null)]
    [InlineData("Otra", null, null)]
    public void A_name_is_needed_and_not_repeated(string name, long? id, string? message) =>
        Assert.Equal(message, EditRules.CheckTagName(name, id, [Racing, Action, Mine]));
}
