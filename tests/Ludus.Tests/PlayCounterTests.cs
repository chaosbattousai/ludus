using Ludus.Domain;

namespace Ludus.Tests;

public class PlayCounterTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 27, 20, 0, 0, TimeSpan.Zero);
    private readonly PlayCounter _counter = new();
    private readonly Dictionary<long, long> _saved = [];

    private void Look(double seconds, params long[] running) => Keep(_counter.Look(running.ToHashSet(), Start.AddSeconds(seconds)));

    private void Keep(IReadOnlyDictionary<long, long> seconds)
    {
        foreach (var (id, more) in seconds) _saved[id] = _saved.GetValueOrDefault(id) + more;
    }

    [Fact]
    public void A_game_counts_from_the_first_look_that_sees_it_to_the_last()
    {
        Look(0);
        Look(15, 1);
        Look(30, 1);
        Look(45, 1);
        Assert.Empty(_saved);
        Look(60);
        Assert.Equal(30, _saved[1]);
        Look(75);
        Keep(_counter.Flush());
        Assert.Equal(30, _saved[1]);
    }

    [Fact]
    public void It_is_saved_each_minute()
    {
        for (var i = 0; i <= 4; i++) Look(i * 15, 1);
        Assert.Equal(60, _saved[1]);
        for (var i = 5; i <= 7; i++) Look(i * 15, 1);
        Assert.Equal(60, _saved[1]);
        Look(120, 1);
        Assert.Equal(120, _saved[1]);
    }

    [Fact]
    public void The_time_that_the_computer_was_asleep_does_not_count()
    {
        Look(0, 1);
        Look(15, 1);
        Look(15 + 8 * 3600, 1);
        Look(30 + 8 * 3600, 1);
        Keep(_counter.Flush());
        Assert.Equal(30, _saved[1]);
    }

    [Theory]
    [InlineData(45, 45)]
    [InlineData(46, 0)]
    [InlineData(-3600, 0)]
    public void A_late_look_counts_and_one_that_is_too_late_or_of_another_clock_does_not(int after, long expected)
    {
        Look(0, 1);
        Look(after, 1);
        Keep(_counter.Flush());
        Assert.Equal(expected, _saved.GetValueOrDefault(1));
    }

    [Fact]
    public void After_the_clock_goes_back_it_is_still_saved_each_minute()
    {
        Look(0, 1);
        for (var i = 0; i <= 4; i++) Look(-7200 + i * 15, 1);
        Assert.Equal(60, _saved[1]);
    }

    [Fact]
    public void Two_games_at_once_count_apart()
    {
        Look(0, 1);
        Look(15, 1, 2);
        Look(30, 1, 2);
        Look(45, 2);
        Assert.Equal(30, _saved[1]);
        Look(60, 2);
        Keep(_counter.Flush());
        Assert.Equal(new Dictionary<long, long> { [1] = 30, [2] = 45 }, _saved);
    }

    [Fact]
    public void Parts_of_a_second_are_not_lost()
    {
        for (var i = 0; i <= 80; i++) Look(i * 15.05, 1);
        Keep(_counter.Flush());
        Assert.Equal(1204, _saved[1]);
    }
}
