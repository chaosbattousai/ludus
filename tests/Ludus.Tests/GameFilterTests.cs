using Ludus.Domain;

namespace Ludus.Tests;

public class GameFilterTests
{
    private static readonly Platform[] Platforms = [Make.Steam, Make.None];
    private static readonly LibraryFolder[] Folders = [Make.Folder(1, @"J:\SteamLibrary"), Make.Folder(2, @"X:\SteamLibrary", enabled: false)];

    private static Game SeenGame(long id, string name, long? folder = 1, DateTime? played = null, bool installed = true,
        bool hidden = false, bool nsfw = false) =>
        Make.SteamGame(id, name, folder, played, installed, hidden, nsfw) with { IsNsfwDecided = true };

    private static string[] Names(IEnumerable<Game> games, string query = "", bool nsfw = false, Platform[]? platforms = null) =>
        GameFilter.ForDrawer(games, platforms ?? Platforms, Folders, query, nsfw).Select(g => g.Name).ToArray();

    [Theory]
    [InlineData("")]
    [InlineData("party")]
    public void Nsfw_games_and_the_rest_are_never_listed_together(string query)
    {
        Game[] games = [SeenGame(1, "Party One"), SeenGame(2, "Party Two", nsfw: true)];
        Assert.Equal(["Party One"], Names(games, query));
        Assert.Equal(["Party Two"], Names(games, query, nsfw: true));
    }

    [Fact]
    public void A_detected_game_waits_until_the_store_was_asked_whether_it_is_nsfw()
    {
        var game = Make.SteamGame(1, "New");
        Assert.Empty(Names([game]));
        Assert.Equal(["New"], Names([game with { StoreAttemptedAt = new DateTime(2026, 1, 1) }]));
        Assert.Equal(["New"], Names([game with { IsNsfwDecided = true }]));
    }

    [Fact]
    public void Hidden_and_uninstalled_games_are_left_out()
    {
        Assert.Empty(Names([SeenGame(1, "A", hidden: true), SeenGame(2, "B", installed: false)]));
    }

    [Fact]
    public void Games_of_a_disabled_folder_are_left_out_and_games_without_folder_are_kept()
    {
        Assert.Equal(["Mine"], Names([SeenGame(1, "A", folder: 2), Make.ManualGame(2, "Mine")]));
    }

    [Fact]
    public void Games_of_a_disabled_platform_are_left_out()
    {
        Assert.Equal(["Mine"], Names([SeenGame(1, "A"), Make.ManualGame(2, "Mine")],
            platforms: [Make.Steam with { IsEnabled = false }, Make.None]));
    }

    [Theory]
    [InlineData("okami", "Ōkami HD")]
    [InlineData("DISCO", "Dead as Disco")]
    [InlineData("  disco ", "Dead as Disco")]
    public void Search_ignores_case_accents_and_outer_spaces(string query, string expected)
    {
        Assert.Equal([expected], Names([SeenGame(1, "Ōkami HD"), SeenGame(2, "Dead as Disco")], query));
    }

    [Fact]
    public void Last_played_goes_first_and_never_played_goes_last_by_name()
    {
        Game[] games =
        [
            SeenGame(1, "Zeta"), SeenGame(2, "Old", played: new DateTime(2025, 1, 1)),
            SeenGame(3, "alpha"), SeenGame(4, "New", played: new DateTime(2026, 1, 1))
        ];
        Assert.Equal(["New", "Old", "alpha", "Zeta"], Names(games));
    }

    [Fact]
    public void Favorites_go_first_in_every_order()
    {
        Game[] games =
        [
            SeenGame(1, "A", played: new DateTime(2025, 1, 1)), SeenGame(2, "B", played: new DateTime(2026, 1, 1)),
            SeenGame(3, "C") with { IsFavorite = true }, SeenGame(4, "D", played: new DateTime(2024, 1, 1)) with { IsFavorite = true }
        ];
        Assert.Equal(["D", "C", "B", "A"], Ordered(GameOrder.LastPlayed));
        Assert.Equal(["C", "D", "A", "B"], Ordered(GameOrder.Name));

        string[] Ordered(GameOrder order) =>
            [.. GameFilter.ForDrawer(games, Platforms, Folders, "", false, order).Select(g => g.Name)];
    }

    [Fact]
    public void By_hours_the_most_played_goes_first_after_the_favorites()
    {
        Game[] games =
        [
            SeenGame(1, "Zeta"), SeenGame(2, "Little") with { PlaySeconds = 60 }, SeenGame(3, "alpha"),
            SeenGame(4, "Much") with { PlaySeconds = 90_000 }, SeenGame(5, "Liked") with { IsFavorite = true }
        ];
        Assert.Equal(["Liked", "Much", "Little", "alpha", "Zeta"],
            GameFilter.ForDrawer(games, Platforms, Folders, "", false, GameOrder.PlayTime).Select(g => g.Name));
    }

    [Fact]
    public void Only_favorites_follows_the_other_rules_too()
    {
        Game[] games =
        [
            SeenGame(1, "A"), SeenGame(2, "B") with { IsFavorite = true }, SeenGame(3, "C", hidden: true) with { IsFavorite = true },
            SeenGame(4, "D", nsfw: true) with { IsFavorite = true }
        ];
        Assert.Equal("B", Assert.Single(GameFilter.ForDrawer(games, Platforms, Folders, "", false, onlyFavorites: true)).Name);
    }

    [Fact]
    public void Settings_list_waits_too_for_the_answer_of_the_store_while_locked()
    {
        Game[] games = [Make.SteamGame(1, "New")];
        Assert.Empty(GameFilter.ForSettings(games, isUnlocked: false));
        Assert.Single(GameFilter.ForSettings(games, isUnlocked: true));
    }

    [Fact]
    public void Settings_list_has_nsfw_games_only_when_unlocked()
    {
        Game[] games = [SeenGame(1, "B", hidden: true), SeenGame(2, "A", nsfw: true)];
        Assert.Equal(["B"], GameFilter.ForSettings(games, isUnlocked: false).Select(g => g.Name));
        Assert.Equal(["A", "B"], GameFilter.ForSettings(games, isUnlocked: true).Select(g => g.Name));
    }
}
