using Ludus.Domain;

namespace Ludus.Tests;

public class StoreWindowWatchTests
{
    private static readonly DateTimeOffset Launched = new(2026, 12, 26, 20, 0, 0, TimeSpan.Zero);
    private readonly StoreWindowWatch _watch = new(Launched);

    private StoreWindowStep At(int seconds, bool running, bool open) => _watch.Next(running, open, Launched.AddSeconds(seconds));

    [Fact]
    public void Nothing_is_closed_before_the_game_starts() => Assert.Equal(StoreWindowStep.Wait, At(20, running: false, open: true));

    [Fact]
    public void Nothing_is_closed_while_playing()
    {
        At(20, running: true, open: true);
        Assert.Equal(StoreWindowStep.Wait, At(4000, running: true, open: true));
    }

    [Fact]
    public void A_window_that_is_there_when_the_game_ends_is_closed_at_once()
    {
        At(20, running: true, open: false);
        Assert.Equal(StoreWindowStep.Close, At(4000, running: false, open: true));
    }

    [Fact]
    public void A_window_that_appears_shortly_after_is_closed()
    {
        At(20, running: true, open: false);
        Assert.Equal(StoreWindowStep.Wait, At(4000, running: false, open: false));
        Assert.Equal(StoreWindowStep.Close, At(4029, running: false, open: true));
    }

    [Fact]
    public void It_stops_looking_when_no_window_appears()
    {
        At(20, running: true, open: false);
        At(4000, running: false, open: false);
        Assert.Equal(StoreWindowStep.Stop, At(4030, running: false, open: false));
    }

    [Fact]
    public void A_window_opened_long_after_the_game_is_left_alone_even_when_the_computer_slept()
    {
        At(20, running: true, open: false);
        At(4000, running: false, open: false);
        Assert.Equal(StoreWindowStep.Stop, At(9000, running: false, open: true));
    }

    [Fact]
    public void It_stops_waiting_for_a_game_that_never_starts()
    {
        Assert.Equal(StoreWindowStep.Wait, At(599, running: false, open: true));
        Assert.Equal(StoreWindowStep.Stop, At(600, running: false, open: true));
    }

    [Fact]
    public void A_short_game_does_not_make_the_window_wait()
    {
        At(20, running: true, open: false);
        Assert.Equal(StoreWindowStep.Close, At(35, running: false, open: true));
    }

    /// <summary>Ubisoft Connect gives up on the game when its window is closed between both.</summary>
    [Fact]
    public void The_window_stays_while_a_starter_gives_way_to_the_game()
    {
        At(20, running: true, open: true);
        Assert.Equal(StoreWindowStep.Wait, At(21, running: false, open: true));
        Assert.Equal(StoreWindowStep.Wait, At(40, running: false, open: true));
        Assert.Equal(StoreWindowStep.Wait, At(41, running: true, open: false));
        Assert.Equal(StoreWindowStep.Close, At(4000, running: false, open: true));
    }

    [Fact]
    public void A_game_that_only_opened_for_a_moment_gets_its_window_closed_later()
    {
        At(20, running: true, open: false);
        Assert.Equal(StoreWindowStep.Wait, At(21, running: false, open: true));
        Assert.Equal(StoreWindowStep.Close, At(41, running: false, open: true));
    }

    [Fact]
    public void A_game_that_comes_long_after_its_starter_is_still_watched()
    {
        At(20, running: true, open: false);
        Assert.Equal(StoreWindowStep.Wait, At(21, running: false, open: false));
        Assert.Equal(StoreWindowStep.Wait, At(60, running: false, open: false));
        At(90, running: true, open: false);
        Assert.Equal(StoreWindowStep.Close, At(4000, running: false, open: true));
    }

    [Fact]
    public void It_stops_waiting_for_the_game_of_a_starter_too()
    {
        At(20, running: true, open: false);
        At(21, running: false, open: false);
        At(60, running: false, open: false);
        Assert.Equal(StoreWindowStep.Stop, At(600, running: false, open: false));
    }

    [Fact]
    public void A_starter_that_gives_way_to_the_game_does_not_use_up_the_close_of_the_real_end()
    {
        At(20, running: true, open: false);
        At(25, running: false, open: true);
        Assert.Equal(StoreWindowStep.Wait, At(28, running: true, open: false));
        Assert.Equal(StoreWindowStep.Close, At(3001, running: false, open: true));
    }

    [Fact]
    public void The_window_that_was_behind_the_game_does_not_use_up_the_one_that_appears_later()
    {
        At(20, running: true, open: true);
        Assert.Equal(StoreWindowStep.Close, At(4000, running: false, open: true));
        Assert.Equal(StoreWindowStep.Wait, At(4001, running: false, open: false));
        Assert.Equal(StoreWindowStep.Close, At(4003, running: false, open: true));
        Assert.Equal(StoreWindowStep.Wait, At(4004, running: false, open: false));
        Assert.Equal(StoreWindowStep.Wait, At(4010, running: false, open: true));
    }

    [Fact]
    public void A_window_that_the_user_opens_again_is_left_alone()
    {
        At(20, running: true, open: false);
        Assert.Equal(StoreWindowStep.Close, At(4000, running: false, open: true));
        Assert.Equal(StoreWindowStep.Wait, At(4001, running: false, open: false));
        Assert.Equal(StoreWindowStep.Wait, At(4010, running: false, open: true));
    }

    [Fact]
    public void A_window_slow_to_close_is_not_another_one()
    {
        At(20, running: true, open: true);
        Assert.Equal(StoreWindowStep.Close, At(4000, running: false, open: true));
        Assert.Equal(StoreWindowStep.Wait, At(4001, running: false, open: true));
        Assert.Equal(StoreWindowStep.Wait, At(4002, running: false, open: false));
        Assert.Equal(StoreWindowStep.Close, At(4003, running: false, open: true));
    }

    [Fact]
    public void A_game_that_restarts_itself_gets_its_window_closed_at_the_real_end()
    {
        At(20, running: true, open: false);
        Assert.Equal(StoreWindowStep.Close, At(200, running: false, open: true));
        At(203, running: true, open: false);
        Assert.Equal(StoreWindowStep.Close, At(4000, running: false, open: true));
    }

    [Fact]
    public void A_window_that_ignores_the_close_or_comes_back_unseen_is_closed_again()
    {
        At(20, running: true, open: false);
        Assert.Equal(StoreWindowStep.Close, At(4000, running: false, open: true));
        Assert.Equal(StoreWindowStep.Wait, At(4001, running: false, open: true));
        Assert.Equal(StoreWindowStep.Close, At(4002, running: false, open: true));
        Assert.Equal(StoreWindowStep.Wait, At(4003, running: false, open: false));
        Assert.Equal(StoreWindowStep.Wait, At(4010, running: false, open: true));
    }

    [Fact]
    public void Trying_again_does_not_use_up_the_close_of_the_window_that_appears_later()
    {
        At(20, running: true, open: true);
        Assert.Equal(StoreWindowStep.Close, At(4000, running: false, open: true));
        Assert.Equal(StoreWindowStep.Close, At(4002, running: false, open: true));
        Assert.Equal(StoreWindowStep.Wait, At(4003, running: false, open: false));
        Assert.Equal(StoreWindowStep.Close, At(4004, running: false, open: true));
    }

    [Fact]
    public void A_window_that_never_closes_is_not_insisted_on_forever()
    {
        At(20, running: true, open: true);
        At(4000, running: false, open: true);
        Assert.Equal(StoreWindowStep.Stop, At(4030, running: false, open: true));
    }
}
