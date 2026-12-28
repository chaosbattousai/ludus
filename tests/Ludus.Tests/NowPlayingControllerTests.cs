using Ludus.App.Controllers;
using Ludus.Domain;
using Ludus.App.Interop;

namespace Ludus.Tests;

public class NowPlayingControllerTests
{
    private sealed class View : INowPlayingView
    {
        public event Action? ModeToggleRequested;
        public event Action? ClockTick;
        public void Toggle() => ModeToggleRequested?.Invoke();
        public void Tick() => ClockTick?.Invoke();
        public Game? Game { get; private set; }
        public bool Compact { get; private set; }
        public TimeSpan Elapsed { get; private set; }
        public int Draws { get; private set; }

        public void ShowNowPlaying(Game? game, string? coverPath, bool compact)
        {
            Draws++;
            Summary = null;
            Game = game;
            Compact = compact;
        }

        public void ShowElapsed(TimeSpan elapsed) => Elapsed = elapsed;

        /// <summary>The seconds of the week, or null when it is not a summary.</summary>
        public long? Summary { get; private set; }

        public void ShowSummary(long weekSeconds) => Summary = weekSeconds;
    }

    private readonly View _view = new();
    private readonly FakeClock _clock = new(DateTime.UnixEpoch);
    private readonly FakeSettings _settings = new();
    private readonly FakeGames _games = new(Make.ManualGame(1, "One"));

    private NowPlayingController NewController() => new(_view, _settings, _games, file => file, _clock, ex => throw ex, game => game.Id * 1000);

    private void Play(NowPlayingController controller, int looks)
    {
        for (var i = 0; i < looks; i++)
        {
            controller.Observe(_games.List(), _clock.GetUtcNow());
            _clock.Advance(TimeSpan.FromSeconds(15));
        }
    }

    [Fact]
    public void Windows_reports_active_time_in_ticks()
    {
        var clock = new AwakeClock();
        var before = clock.GetUtcNow();
        Assert.True(clock.GetUtcNow() >= before);
    }

    [Fact]
    public void A_short_sleep_or_a_wall_clock_adjustment_does_not_advance_the_session()
    {
        long activeTicks = 0;
        var clock = new AwakeClock(() => activeTicks);
        using var controller = new NowPlayingController(_view, _settings, _games, file => file, clock, ex => throw ex, _ => 0);
        controller.Observe(_games.List(), clock.GetUtcNow());
        activeTicks += TimeSpan.FromSeconds(5).Ticks;
        _view.Tick();
        Assert.Equal(TimeSpan.FromSeconds(5), _view.Elapsed);
        // After 20 seconds asleep Windows still reports five seconds of active time.
        _view.Tick();
        Assert.Equal(TimeSpan.FromSeconds(5), _view.Elapsed);
        activeTicks += TimeSpan.FromSeconds(10).Ticks;
        controller.Observe(_games.List(), clock.GetUtcNow());
        Assert.Equal(TimeSpan.FromSeconds(15), _view.Elapsed);
    }

    [Fact]
    public void The_clock_updates_only_the_duration_and_the_arrow_preserves_other_settings()
    {
        using (var controller = NewController())
        {
            controller.Observe(_games.List(), _clock.GetUtcNow());
            Assert.False(_view.Compact);
            var draws = _view.Draws;
            _clock.Advance(TimeSpan.FromSeconds(4));
            _view.Tick();
            Assert.Equal(draws, _view.Draws);
            Assert.Equal(TimeSpan.FromSeconds(4), _view.Elapsed);
            _settings.Save(_settings.Get() with { Columns = 5 });
            _view.Toggle();
            Assert.Equal(5, _settings.Get().Columns);
            Assert.True(_settings.Get().NowPlayingCompact);
            Assert.True(_view.Compact);
            Assert.Equal(TimeSpan.FromSeconds(4), _view.Elapsed);
        }
        _view.Toggle();
        using var restarted = NewController();
        restarted.Observe(_games.List(), _clock.GetUtcNow());
        Assert.True(_view.Compact);
        Assert.Equal(TimeSpan.Zero, _view.Elapsed);
        _settings.Save(_settings.GetDefaults());
        restarted.ApplySettings();
        Assert.False(_view.Compact);
    }

    [Fact]
    public void Drawer_temporarily_hides_the_game_and_does_not_restore_a_finished_game()
    {
        using var controller = NewController();
        controller.Observe(_games.List(), _clock.GetUtcNow());
        controller.SetDrawerOpen(true);
        Assert.Null(_view.Game);
        _clock.Advance(TimeSpan.FromSeconds(2));
        controller.SetDrawerOpen(false);
        Assert.Equal("One", _view.Game?.Name);
        Assert.Equal(TimeSpan.FromSeconds(2), _view.Elapsed);
        controller.SetDrawerOpen(true);
        controller.Observe([], _clock.GetUtcNow());
        controller.SetDrawerOpen(false);
        Assert.Null(_view.Game);
    }

    [Fact]
    public void A_late_snapshot_cannot_reveal_a_game_just_marked_private()
    {
        using var controller = NewController();
        var stale = _games.List();
        controller.Observe(stale, _clock.GetUtcNow());
        Assert.NotNull(_view.Game);
        _games.Modify(1, g => g with { IsNsfw = true });
        controller.RefreshLibrary();
        Assert.Null(_view.Game);
        controller.Observe(stale, _clock.GetUtcNow());
        Assert.Null(_view.Game);
    }

    [Fact]
    public void A_game_that_ends_leaves_its_summary_for_a_while()
    {
        using var controller = NewController();
        Play(controller, 6);
        controller.Observe([], _clock.GetUtcNow());
        Assert.Equal(("One", TimeSpan.FromSeconds(75), 1000L), (_view.Game!.Name, _view.Elapsed, _view.Summary));
        _clock.Advance(TimeSpan.FromSeconds(14));
        _view.Tick();
        controller.Observe([], _clock.GetUtcNow());
        Assert.Equal((1000L, TimeSpan.FromSeconds(75)), (_view.Summary, _view.Elapsed));
        _clock.Advance(TimeSpan.FromSeconds(1));
        _view.Tick();
        Assert.Null(_view.Game);
        Assert.Null(_view.Summary);
    }

    [Theory]
    [InlineData(4, 15)]
    [InlineData(6, 0)]
    public void A_short_session_or_the_setting_off_leave_no_summary(int looks, int seconds)
    {
        _settings.Save(_settings.Get() with { SummarySeconds = seconds });
        using var controller = NewController();
        Play(controller, looks);
        controller.Observe([], _clock.GetUtcNow());
        Assert.Null(_view.Game);
    }

    [Fact]
    public void Another_game_takes_the_place_of_the_summary()
    {
        using var controller = NewController();
        Play(controller, 6);
        controller.Observe([], _clock.GetUtcNow());
        controller.Observe(_games.List(), _clock.GetUtcNow());
        Assert.Equal((null, TimeSpan.Zero), (_view.Summary, _view.Elapsed));
        controller.Observe([], _clock.GetUtcNow());
        Assert.Null(_view.Game);
    }

    [Fact]
    public void A_game_that_becomes_private_leaves_no_summary_and_takes_off_the_one_there_was()
    {
        using var controller = NewController();
        Play(controller, 6);
        _games.Modify(1, g => g with { IsNsfw = true });
        controller.Observe([], _clock.GetUtcNow());
        Assert.Null(_view.Game);

        _games.Modify(1, g => g with { IsNsfw = false });
        Play(controller, 6);
        controller.Observe([], _clock.GetUtcNow());
        Assert.NotNull(_view.Summary);
        _games.Modify(1, g => g with { IsNsfw = true });
        controller.RefreshLibrary();
        Assert.Null(_view.Game);
    }

    [Fact]
    public void The_drawer_hides_the_summary_and_the_arrow_keeps_it()
    {
        using var controller = NewController();
        Play(controller, 6);
        controller.Observe([], _clock.GetUtcNow());
        _view.Toggle();
        Assert.Equal((true, 1000L, TimeSpan.FromSeconds(75)), (_view.Compact, _view.Summary, _view.Elapsed));
        controller.SetDrawerOpen(true);
        Assert.Null(_view.Game);
        controller.SetDrawerOpen(false);
        Assert.Equal(1000L, _view.Summary);
        controller.SetDrawerOpen(true);
        _clock.Advance(TimeSpan.FromSeconds(20));
        controller.SetDrawerOpen(false);
        Assert.Null(_view.Game);
    }
}
