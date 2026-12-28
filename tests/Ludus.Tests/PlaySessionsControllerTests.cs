using System.Windows;
using System.Windows.Controls.Primitives;
using Ludus.App.Controllers;
using Ludus.App.Views.Settings;
using Ludus.Domain;

namespace Ludus.Tests;

[Collection(LanguageChange.Name)]
public class PlaySessionsControllerTests
{
    private static readonly DateTime Start = new(2026, 12, 26, 20, 0, 0);
    private readonly FakeGames _games = new(
        Make.ManualGame(1, "One") with { PlaySeconds = 1000 }, Make.SteamGame(2, "Of Steam") with { PlaySeconds = 1000, IsNsfwDecided = true },
        Make.ManualGame(3, "Secret", nsfw: true));
    private readonly FakeSessions _sessions = new(
        new PlaySession(1, 1, Start, Start.AddSeconds(130), 130), new PlaySession(2, 3, Start.AddHours(1), Start.AddHours(2), 3600));
    private bool _unlocked;
    private readonly PlaySessionsController _controller;

    public PlaySessionsControllerTests() => _controller = new PlaySessionsController(
        _sessions, _games, new FakePlatforms(Make.Steam, Make.None), () => _unlocked, new FakeClock(new DateTime(2026, 12, 27, 12, 0, 0)));

    private long Hours(long game) => _games.Get(game)!.PlaySeconds;

    [Fact]
    public void The_ones_of_private_games_are_only_there_with_the_lock_open()
    {
        Assert.Equal(["One"], _controller.List().Select(r => r.GameName));
        Assert.DoesNotContain(_controller.ListGames(), g => g.Name == "Secret");
        _unlocked = true;
        Assert.Equal(["Secret", "One"], _controller.List().Select(r => r.GameName));
    }

    [Fact]
    public void Adding_one_adds_its_time_to_the_hours_and_moves_the_last_session()
    {
        Assert.Null(_controller.Save(new SessionDraft(null, 1, Start.Date, "22:00", 60)));
        Assert.Contains(new PlaySession(3, 1, Start.Date.AddHours(22), Start.Date.AddHours(23), 3600), _sessions.List());
        Assert.Equal((4600L, Start.Date.AddHours(23)), (Hours(1), _games.Get(1)!.LastPlayed));
    }

    [Fact]
    public void Changing_the_length_changes_the_hours_by_the_difference_and_the_same_minutes_keep_the_seconds()
    {
        Assert.Null(_controller.Save(new SessionDraft(1, 1, Start.Date, "20:00", 2, 2)));
        Assert.Equal((130L, 1000L), (_sessions.Get(1)!.Seconds, Hours(1)));
        Assert.Null(_controller.Save(new SessionDraft(1, 1, Start.Date, "20:00", 1, 2)));
        Assert.Equal((60L, 930L), (_sessions.Get(1)!.Seconds, Hours(1)));
    }

    [Fact]
    public void Time_played_while_the_form_was_open_is_not_lost()
    {
        _sessions.Extend(1, 1, Start.AddSeconds(2530), 2400);
        Assert.Null(_controller.Save(new SessionDraft(1, 1, Start.Date, "19:00", 2, 2)));
        Assert.Equal((2530L, Start.AddHours(-1).AddSeconds(2530), 1000L), (_sessions.Get(1)!.Seconds, _sessions.Get(1)!.EndedAt, Hours(1)));
    }

    [Fact]
    public void The_last_session_goes_back_when_the_latest_is_moved_or_deleted()
    {
        _games.Modify(1, g => g with { LastPlayed = Start.AddSeconds(130) });
        _controller.Save(new SessionDraft(null, 1, Start.Date, "22:00", 60));
        _controller.Delete(3);
        Assert.Equal(Start.AddSeconds(130), _games.Get(1)!.LastPlayed);
        _controller.Save(new SessionDraft(1, 1, Start.Date, "10:00", 2, 2));
        Assert.Equal(Start.Date.AddHours(10).AddSeconds(130), _games.Get(1)!.LastPlayed);
        // Without another one, what was known is better than nothing.
        _controller.Delete(1);
        Assert.Equal(Start.Date.AddHours(10).AddSeconds(130), _games.Get(1)!.LastPlayed);
    }

    [Fact]
    public void Deleting_an_older_one_leaves_the_last_session()
    {
        _games.Modify(1, g => g with { LastPlayed = Start.AddDays(1) });
        _controller.Delete(1);
        Assert.Equal(Start.AddDays(1), _games.Get(1)!.LastPlayed);
    }

    [Fact]
    public void Deleting_takes_the_time_off_but_never_below_zero()
    {
        _controller.Delete(1);
        Assert.Equal(870, Hours(1));
        _controller.Delete(2);
        Assert.Equal(0, Hours(3));
        Assert.Empty(_sessions.List());
        _controller.Delete(99);
    }

    [Fact]
    public void The_hours_of_a_game_of_Steam_are_the_ones_of_Steam()
    {
        Assert.Null(_controller.Save(new SessionDraft(1, 2, Start.Date, "20:00", 2)));
        Assert.Equal((870L, 1000L), (Hours(1), Hours(2)));
    }

    [Theory]
    [InlineData(null, "20:00", 10, "Elige un juego.")]
    [InlineData(3L, "20:00", 10, "Elige un juego.")]
    [InlineData(1L, "25:00", 10, "Revisa el día y la hora.")]
    [InlineData(1L, "20:00", 0, "Minutos: entre 1 y 1440.")]
    [InlineData(1L, "20:00", 1441, "Minutos: entre 1 y 1440.")]
    [InlineData(1L, "20:00", 1200, "Esa hora aún no llega.")]
    public void What_is_wrong_is_said_and_nothing_is_saved(long? game, string time, int minutes, string expected)
    {
        Assert.Equal(expected, _controller.Save(new SessionDraft(null, game, Start.Date, time, minutes)));
        Assert.Equal(2, _sessions.List().Count);
        Assert.Equal(1000, Hours(1));
    }

    [Fact]
    public void The_tab_edits_the_selected_one_and_keeps_what_is_typed_when_it_is_read_again() => OnScreenThread.Run(() =>
    {
        var tab = new SessionsTab(_controller);
        tab.Reload();
        Assert.False(tab.EditButton.IsEnabled);
        tab.Rows.SelectedIndex = 0;
        Assert.Equal((1L, Start.Date, "2"), ((long)tab.GameBox.SelectedValue, tab.DayBox.SelectedDate, tab.MinutesBox.Text));
        tab.MinutesBox.Text = "5";
        tab.Reload();
        Assert.Equal("5", tab.MinutesBox.Text);
        tab.EditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Equal(300, _sessions.Get(1)!.Seconds);

        tab.Rows.SelectedIndex = 0;
        _sessions.Extend(1, 1, Start.AddMinutes(45), 2400);
        tab.Reload();
        tab.TimeBox.Text = "19:00";
        tab.EditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Equal((2700L, Start.AddHours(-1)), (_sessions.Get(1)!.Seconds, _sessions.Get(1)!.StartedAt));

        _games.Modify(1, g => g with { IsNsfw = true });
        tab.Reload();
        Assert.Empty(tab.Rows.Items);
        Assert.Null(tab.GameBox.SelectedValue);
        Assert.Equal("", tab.MinutesBox.Text);
    });
}
