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
            Game = game;
            Compact = compact;
        }

        public void ShowElapsed(TimeSpan elapsed) => Elapsed = elapsed;
    }

    private readonly View _view = new();
    private readonly FakeClock _clock = new(DateTime.UnixEpoch);
    private readonly FakeSettings _settings = new();
    private readonly FakeGames _games = new(Make.ManualGame(1, "One"));

    private NowPlayingController NewController() => new(_view, _settings, _games, file => file, _clock, ex => throw ex);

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
        using var controller = new NowPlayingController(_view, _settings, _games, file => file, clock, ex => throw ex);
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
}
