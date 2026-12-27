using Ludus.App.Controllers;
using Ludus.Domain;

namespace Ludus.Tests;

public class PlayTimeControllerTests
{
    private const string Program = @"J:\Games\Mine\bin\game.exe";

    private sealed class FakePrograms : IRunningPrograms
    {
        public string[] Running { get; set; } = [];
        public Exception? Failure { get; set; }
        public IReadOnlyList<string> List() => Failure is { } failure ? throw failure : Running;
    }

    private readonly FakeClock _clock = new(new DateTime(2026, 12, 27, 20, 0, 0));
    private readonly FakePrograms _programs = new();
    private readonly FakeGames _games = new(Make.ManualGame(1, "Mine") with { PlaySeconds = 100 }, Make.SteamGame(2, "Of Steam"));
    private readonly List<Exception> _errors = [];
    private readonly PlayTimeController _controller;

    public PlayTimeControllerTests() => _controller = new PlayTimeController(
        _games, new FakeFolders(_games, Make.Folder(1, @"J:\SteamLibrary")), new FakePlatforms(Make.Steam, Make.None), _programs, _clock, _errors.Add);

    private void Look(int times, params string[] running)
    {
        _programs.Running = running;
        for (var i = 0; i < times; i++)
        {
            Assert.True(_controller.Look());
            _clock.Advance(PlayTimeController.Interval);
        }
    }

    private long Seconds(long id = 1) => _games.Get(id)!.PlaySeconds;

    [Fact]
    public void The_time_is_added_to_the_one_it_had()
    {
        // Several programs of one game count once.
        Look(3, Program, @"J:\Games\Mine\launcher.exe");
        Look(1);
        Assert.Equal(130, Seconds());
        Assert.Empty(_errors);
    }

    [Fact]
    public void A_game_of_Steam_is_never_counted()
    {
        Look(6, @"J:\SteamLibrary\steamapps\common\Of Steam\game.exe");
        Look(1);
        Assert.Equal(0, Seconds(2));
    }

    [Fact]
    public void What_the_user_changes_meanwhile_stays()
    {
        Look(3, Program);
        _games.Modify(1, g => g with { Name = "Renamed", IsNsfw = true });
        Look(1);
        Assert.Equal(("Renamed", true, 130L), (_games.Get(1)!.Name, _games.Get(1)!.IsNsfw, Seconds()));
    }

    [Fact]
    public void Stopping_saves_what_is_left_and_ends()
    {
        Look(3, Program);
        _controller.Stop();
        Assert.Equal(130, Seconds());
        Assert.False(_controller.Look());
        _controller.Stop();
        Assert.Equal(130, Seconds());
    }

    [Fact]
    public void A_game_deleted_while_it_runs_is_not_an_error()
    {
        Look(3, Program);
        _games.Delete(1);
        Look(3, Program);
        _controller.Stop();
        Assert.Empty(_errors);
    }

    [Fact]
    public void A_failure_is_said_once_and_does_not_stop_the_rest()
    {
        Look(2, Program);
        _programs.Failure = new InvalidOperationException();
        Look(2, Program);
        Assert.Single(_errors);
        _programs.Failure = null;
        Look(2, Program);
        _programs.Failure = new InvalidOperationException();
        Look(1, Program);
        Assert.Equal(2, _errors.Count);
        _controller.Stop();
        // The gap of the failures is as long as a late look, so it counts.
        Assert.Equal(175, Seconds());
    }

    [Fact]
    public void What_could_not_be_saved_is_saved_later_and_the_rest_at_once()
    {
        _games.Add(Make.ManualGame(0, "Other"));
        var others = @"J:\Games\Other\game.exe";
        _games.Failure = id => id == 1 ? new InvalidOperationException() : null;
        Look(5, Program, others);
        Assert.Equal((100L, 60L), (Seconds(), Seconds(3)));
        Assert.Single(_errors);
        // The game ends while it still fails.
        Look(2);
        Assert.Equal(100, Seconds());
        _games.Failure = null;
        Look(1);
        Assert.Equal((160L, 60L), (Seconds(), Seconds(3)));
    }

    [Fact]
    public void Two_minutes_are_saved_while_the_game_goes_on()
    {
        Look(9, Program);
        Assert.Equal(220, Seconds());
    }
}
