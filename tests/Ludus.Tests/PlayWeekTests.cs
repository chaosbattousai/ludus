using Ludus.Domain;

namespace Ludus.Tests;

public class PlayWeekTests
{
    private static readonly DateTime Monday = new(2026, 12, 21);
    private static readonly Game One = Make.ManualGame(1, "One"), Two = Make.ManualGame(2, "Two");

    private static PlaySession Session(long game, DateTime start, long seconds) => new(0, game, start, start.AddSeconds(seconds), seconds);

    [Theory]
    [InlineData("2026-12-27", DayOfWeek.Monday, "2026-12-21")]
    [InlineData("2026-12-21", DayOfWeek.Monday, "2026-12-21")]
    [InlineData("2026-12-27", DayOfWeek.Sunday, "2026-12-27")]
    [InlineData("2027-01-01", DayOfWeek.Sunday, "2026-12-27")]
    public void The_week_starts_on_the_day_that_Windows_says(string day, DayOfWeek first, string expected) =>
        Assert.Equal(DateTime.Parse(expected), PlayWeek.StartOf(DateTime.Parse(day).AddHours(23), first));

    [Fact]
    public void Each_day_adds_what_began_in_it_and_the_most_played_goes_first()
    {
        var week = PlayWeek.Of(Monday,
        [
            Session(1, Monday.AddHours(23.5), 7200), Session(2, Monday.AddDays(6).AddHours(23), 9000), Session(1, Monday.AddHours(8), 600),
            Session(1, Monday.AddDays(7), 50), Session(1, Monday.AddSeconds(-1), 50), Session(3, Monday, 50)
        ], [One, Two]);
        Assert.Equal([7800L, 0, 0, 0, 0, 0, 9000], week.Days);
        Assert.Equal([(2L, 9000L), (1L, 7800L)], week.Games.Select(g => (g.Game.Id, g.Seconds)));
        Assert.Equal(16800, week.Seconds);
    }

    [Fact]
    public void Only_what_the_list_may_show_counts()
    {
        Game[] games = [One, Two with { IsHidden = true }, Make.ManualGame(3, "Secret", nsfw: true), Make.SteamGame(4, "New"), Make.ManualGame(5, "Gone") with { IsInstalled = false },
            Make.SteamGame(6, "Of a folder that is off", folder: 9) with { IsNsfwDecided = true }, Make.ManualGame(7, "Of a store that is off") with { PlatformId = Make.Ea.Id }];
        Platform[] platforms = [Make.Steam, Make.None, Make.Ea with { IsEnabled = false }];
        LibraryFolder[] folders = [Make.Folder(9, @"X:\SteamLibrary", enabled: false)];
        Assert.Equal([1L, 5], GameFilter.ForWeek(games, platforms, folders, showNsfw: false).Select(g => g.Id));
        Assert.Equal([3L], GameFilter.ForWeek(games, platforms, folders, showNsfw: true).Select(g => g.Id));
    }

    [Theory]
    [InlineData(59, "")]
    [InlineData(2700, "45 min")]
    [InlineData(3600, "1 h")]
    [InlineData(5078, "1 h 24 min")]
    public void A_short_time_is_said_with_its_minutes(long seconds, string expected) => Assert.Equal(expected, PlayTime.Exact(seconds));
}
