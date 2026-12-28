using Ludus.Domain;

namespace Ludus.Tests;

public class SessionRecorderTests
{
    private static readonly DateTime Start = new(2026, 12, 27, 20, 0, 0);
    private readonly SessionRecorder _recorder = new();
    private DateTimeOffset _awake = new(Start, TimeSpan.Zero);
    private DateTime _local = Start;
    private long _nextId = 10;

    private IReadOnlyList<PlaySession> Look(params long[] running)
    {
        var due = _recorder.Look(running.ToHashSet(), _awake, _local);
        _awake += TimeSpan.FromSeconds(15);
        _local += TimeSpan.FromSeconds(15);
        return due;
    }

    private List<PlaySession> Play(int looks, params long[] running)
    {
        var saved = new List<PlaySession>();
        for (var i = 0; i < looks; i++)
        {
            foreach (var due in Look(running))
            {
                saved.Add(due);
                _recorder.Saved(due, due.Id == 0 ? _nextId++ : due.Id);
            }
        }

        return saved;
    }

    [Fact]
    public void A_session_is_kept_from_its_first_minute_and_then_grows()
    {
        Assert.Empty(Play(4, 1));
        Assert.Equal(new PlaySession(0, 1, Start, Start.AddSeconds(60), 60), Assert.Single(Play(1, 1)));
        Assert.Equal(new PlaySession(10, 1, Start, Start.AddSeconds(120), 60), Assert.Single(Play(4, 1)));
        Play(1, 1);
        Assert.Equal(new PlaySession(10, 1, Start, Start.AddSeconds(135), 15), Assert.Single(Play(1)));
        Assert.Empty(Play(3));
    }

    [Fact]
    public void Under_a_minute_it_is_not_kept()
    {
        Play(4, 1);
        Assert.Empty(Play(2));
        Assert.Empty(_recorder.Finish());
    }

    [Fact]
    public void Playing_again_is_another_session()
    {
        Play(6, 1);
        Play(1);
        var again = _local;
        Assert.Equal((0L, again), Play(5, 1).Select(s => (s.Id, s.StartedAt)).Single());
    }

    [Fact]
    public void The_time_asleep_does_not_count_and_does_not_cut_the_session()
    {
        Play(5, 1);
        _local += TimeSpan.FromHours(8);
        var after = Assert.Single(Play(4, 1));
        Assert.Equal((10L, Start, 60L), (after.Id, after.StartedAt, after.Seconds));
        Assert.Equal(Start.AddHours(8).AddSeconds(120), after.EndedAt);
    }

    [Fact]
    public void What_was_not_saved_comes_again_with_the_rest_even_after_the_game_ended()
    {
        for (var i = 0; i < 5; i++) Look(1);
        var retried = Assert.Single(Look(1));
        Assert.Equal((0L, 75L), (retried.Id, retried.Seconds));
        Assert.Equal(75, Assert.Single(Look()).Seconds);
        Assert.Equal(75, Assert.Single(Look(1)).Seconds);
        Assert.Equal(75, Assert.Single(Play(1, 1)).Seconds);
        Assert.Empty(Play(1));
    }

    [Fact]
    public void Two_games_have_their_own_sessions_and_closing_gives_what_is_left()
    {
        Play(2, 1);
        Play(6, 1, 2);
        Assert.Equal([(1L, 45L), (2L, 15L)], _recorder.Finish().Select(s => (s.GameId, s.Seconds)).Order());
    }

    [Fact]
    public void A_forgotten_one_does_not_come_again()
    {
        for (var i = 0; i < 4; i++) Look(1);
        _recorder.Forget(Assert.Single(Look(1)));
        Assert.Empty(Look());
    }
}
