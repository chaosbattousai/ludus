using Ludus.Domain;

namespace Ludus.Tests;

public class NowPlayingSessionTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.UnixEpoch;
    private readonly NowPlayingSession _session = new();
    private readonly Game _one = Make.ManualGame(1, "One");
    private readonly Game _two = Make.ManualGame(2, "Two");

    [Fact]
    public void A_failed_lookup_is_not_a_public_age_classification()
    {
        var pending = Make.SteamGame(3, "Pending") with { StoreAttemptedAt = Start.DateTime };
        _session.Observe([pending], Start);
        Assert.Null(_session.Current(Start));
        _session.Observe([pending with { IsNsfwDecided = true }], Start.AddSeconds(15));
        Assert.NotNull(_session.Current(Start.AddSeconds(15)));
        _session.Refresh(_ => pending);
        Assert.Null(_session.Current(Start.AddSeconds(15)));
    }

    [Fact]
    public void Hidden_games_and_games_waiting_for_their_age_mark_stay_off_the_public_bar()
    {
        var pending = Make.SteamGame(3, "Pending");
        _session.Observe([pending, _one with { IsHidden = true }], Start);
        Assert.Null(_session.Current(Start));
        _session.Observe([pending with { IsNsfwDecided = true }], Start.AddSeconds(15));
        Assert.Equal(pending.Id, _session.Current(Start.AddSeconds(15))!.Game.Id);
        _session.Refresh(_ => pending);
        Assert.Null(_session.Current(Start.AddSeconds(15)));
    }

    [Fact]
    public void Interpolation_is_not_counted_twice_and_stops_when_the_game_exits()
    {
        _session.Observe([_one], Start);
        Assert.Equal(TimeSpan.Zero, _session.Current(Start)!.Elapsed);
        for (var seconds = 15; seconds <= 5070; seconds += 15)
        {
            var now = Start.AddSeconds(seconds);
            Assert.Equal(TimeSpan.FromSeconds(seconds - 1), _session.Current(now.AddSeconds(-1))!.Elapsed);
            _session.Observe([_one], now);
        }
        Assert.Equal(new TimeSpan(1, 24, 38), _session.Current(Start.AddSeconds(5078))!.Elapsed);
        _session.Observe([], Start.AddSeconds(5085));
        Assert.Null(_session.Current(Start.AddSeconds(5086)));
    }

    [Fact]
    public void The_latest_game_takes_priority_and_the_other_keeps_its_time()
    {
        _session.Observe([_one], Start);
        _session.Observe([_two, _one], Start.AddSeconds(15));
        Assert.Equal(_two, _session.Current(Start.AddSeconds(20))!.Game);
        _session.Observe([_one, _two with { IsNsfw = true }], Start.AddSeconds(30));
        Assert.Equal(new NowPlayingState(_one, TimeSpan.FromSeconds(30)), _session.Current(Start.AddSeconds(30)));
        _session.Observe([_one with { IsNsfw = true }], Start.AddSeconds(45));
        Assert.Null(_session.Current(Start.AddSeconds(45)));
    }

    [Fact]
    public void A_tie_is_stable_and_sleep_and_clock_changes_do_not_advance_time()
    {
        _session.Observe([_two, _one], Start);
        _session.Observe([_one, _two], Start.AddSeconds(15));
        Assert.Equal(_one, _session.Current(Start.AddSeconds(15))!.Game);
        _session.Observe([_one], Start.AddHours(2));
        _session.Observe([_one], Start);
        Assert.Equal(TimeSpan.FromSeconds(15), _session.Current(Start.AddSeconds(46))!.Elapsed);
    }
}
