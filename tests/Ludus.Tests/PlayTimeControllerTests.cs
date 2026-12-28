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
        public int Reads { get; private set; }
        public IReadOnlyList<string> List()
        {
            Reads++;
            return Failure is { } failure ? throw failure : Running;
        }
    }

    private readonly FakeClock _clock = new(new DateTime(2026, 12, 27, 20, 0, 0));
    // Apart from the other one, which stops while the computer sleeps.
    private readonly FakeClock _systemClock = new(new DateTime(2026, 12, 28, 9, 30, 0));
    private readonly FakePrograms _programs = new();
    private readonly FakeGames _games = new(Make.ManualGame(1, "Mine") with { PlaySeconds = 100 }, Make.SteamGame(2, "Of Steam"));
    private readonly FakeSessions _sessions = new();
    private readonly List<Exception> _errors = [];
    private readonly PlayTimeController _controller;

    public PlayTimeControllerTests() => _controller = new PlayTimeController(
        _games, new FakeFolders(_games, Make.Folder(1, @"J:\SteamLibrary")), new FakePlatforms(Make.Steam, Make.None), _programs, _clock, _errors.Add, new FakeExclusions("setup"), _systemClock, _sessions);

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
    public void A_disabled_library_still_protects_its_private_alias()
    {
        _games.Modify(2, g => g with { FolderName = "Mine", IsNsfw = true, IsNsfwDecided = true });
        const string target = @"J:\SteamLibrary\steamapps\common\Mine\game.exe";
        _games.Add(Make.ManualGame(0, "Shortcut") with { LaunchTarget = target });
        var controller = new PlayTimeController(_games, new FakeFolders(_games, Make.Folder(1, @"J:\SteamLibrary", enabled: false)),
            new FakePlatforms(Make.Steam, Make.None), _programs, _clock, _errors.Add, new FakeExclusions(), _systemClock, _sessions);
        IReadOnlyList<Game>? observed = null;
        controller.GamesObserved += (games, _) => observed = games;
        _programs.Running = [target];
        controller.Look();
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<Game>>(observed));
    }

    [Fact]
    public void Excluded_installers_do_not_start_a_session_in_the_game_root_or_a_subfolder()
    {
        _games.Modify(2, g => g with { FolderName = "Mine", IsNsfwDecided = true });
        IReadOnlyList<Game>? observed = null;
        _controller.GamesObserved += (games, _) => observed = games;
        Look(1, @"J:\SteamLibrary\steamapps\common\Mine\setup.exe", @"J:\SteamLibrary\steamapps\common\Mine\_CommonRedist\DXSETUP.exe");
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<Game>>(observed));
    }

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
    public void Counting_also_records_the_last_session_with_the_clock_of_the_system()
    {
        Look(3, Program);
        Look(1);
        Assert.Equal(new DateTime(2026, 12, 28, 9, 30, 0), _games.Get(1)!.LastPlayed);
        Assert.Null(_games.Get(2)!.LastPlayed);
    }

    [Fact]
    public void A_session_that_ended_before_the_computer_slept_keeps_its_time()
    {
        Look(3, Program);
        _systemClock.Advance(TimeSpan.FromHours(9));
        Look(1);
        Assert.Equal((new DateTime(2026, 12, 28, 9, 30, 0), 130L), (_games.Get(1)!.LastPlayed, Seconds()));
    }

    [Fact]
    public void A_session_saved_later_keeps_its_time()
    {
        _games.Failure = _ => new InvalidOperationException();
        Look(3, Program);
        Look(1);
        _systemClock.Advance(TimeSpan.FromHours(9));
        _games.Failure = null;
        Look(1);
        Assert.Equal((new DateTime(2026, 12, 28, 9, 30, 0), 130L), (_games.Get(1)!.LastPlayed, Seconds()));
    }

    [Fact]
    public void A_later_session_is_not_replaced()
    {
        var later = new DateTime(2026, 12, 29);
        _games.Modify(1, g => g with { LastPlayed = later });
        Look(3, Program);
        Look(1);
        Assert.Equal((later, 130L), (_games.Get(1)!.LastPlayed, Seconds()));
    }

    [Fact]
    public void A_game_of_Steam_is_never_counted()
    {
        Look(6, @"J:\SteamLibrary\steamapps\common\Of Steam\game.exe");
        Look(1);
        Assert.Equal(0, Seconds(2));
    }

    [Fact]
    public void Steam_is_observed_after_the_library_scan_without_adding_to_its_imported_time()
    {
        const string path = @"J:\SteamLibrary";
        var found = new ScannedGame("2", "Display Name", "steam://rungameid/2", null) { FolderName = "Game Files", PlaySeconds = 456 };
        var scan = new ScanOutput([path], [new ScannedLibrary(path, true, [found])]);
        var (_, updated) = ScanMerger.Merge(_games.List(), [Make.Folder(1, path)], scan, Make.Steam.Id);
        _games.Modify(2, _ => Assert.Single(updated));
        var start = _clock.GetUtcNow();
        var observed = new List<(IReadOnlyList<Game> Games, DateTimeOffset At)>();
        _controller.GamesObserved += (games, at) => observed.Add((games, at));

        Look(6, Program, path + @"\steamapps\common\Game Files\game.exe");
        Look(1);

        Assert.Equal(7, _programs.Reads);
        Assert.Equal(7, observed.Count);
        Assert.All(observed.Take(6), snapshot => Assert.Equal([1L, 2L], snapshot.Games.Select(game => game.Id).Order()));
        Assert.Equal(start.AddSeconds(75), observed[5].At);
        Assert.Empty(observed[6].Games);
        Assert.Equal(456, Seconds(2));
        Assert.Equal(175, Seconds());
    }

    [Fact]
    public void An_unreadable_process_list_does_not_publish_an_empty_observation()
    {
        var observed = new List<IReadOnlyList<Game>>();
        _controller.GamesObserved += (games, _) => observed.Add(games);

        Look(1, Program);
        _programs.Failure = new InvalidOperationException();
        Look(1);
        _programs.Failure = null;
        Look(1);

        Assert.Equal(2, observed.Count);
        Assert.Equal(1, Assert.Single(observed[0]).Id);
        Assert.Empty(observed[1]);
        Assert.Single(_errors);
    }

    [Fact]
    public void An_installer_store_or_ambiguous_process_does_not_identify_a_game()
    {
        IReadOnlyList<Game>? observed = null;
        _controller.GamesObserved += (games, _) => observed = games;

        Look(1, @"J:\Games\Mine\__Installer\setup.exe", @"J:\Games\Mine\steam.exe", "game.exe");
        Assert.NotNull(observed);
        Assert.Empty(observed);

        _games.Add(Make.ManualGame(0, "Private", nsfw: true) with { LaunchTarget = @"J:\Games\Mine\private.exe" });
        Look(1, @"J:\Games\Mine\bin\engine.exe");
        Assert.NotNull(observed);
        Assert.Empty(observed);

        Look(1, @"J:\Games\Mine\game.exe");
        Assert.Equal(1, Assert.Single(observed).Id);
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
    public void A_failed_time_save_still_publishes_the_successful_process_observation()
    {
        var observed = new List<IReadOnlyList<Game>>();
        _controller.GamesObserved += (games, _) => observed.Add(games);
        _games.Failure = _ => new InvalidOperationException();

        Look(2, Program);
        Look(1);

        Assert.Equal(3, observed.Count);
        Assert.Empty(observed[^1]);
        Assert.Single(_errors);
    }

    [Fact]
    public void Two_minutes_are_saved_while_the_game_goes_on()
    {
        Look(9, Program);
        Assert.Equal(220, Seconds());
    }

    private static readonly DateTime Began = new(2026, 12, 28, 9, 30, 0);
    private const string OfSteam = @"J:\SteamLibrary\steamapps\common\Of Steam\game.exe";

    [Fact]
    public void Every_game_has_its_sessions_also_the_ones_of_Steam()
    {
        _games.Modify(2, g => g with { FolderName = "Of Steam" });
        Look(6, Program, OfSteam);
        Look(1);
        Assert.Equal([(1L, Began, 75L), (2L, Began, 75L)], _sessions.List().Select(s => (s.GameId, s.StartedAt, s.Seconds)).Order());
        Assert.Equal((175L, 0L), (Seconds(), Seconds(2)));
    }

    [Fact]
    public void Games_that_share_a_program_do_not_multiply_the_time()
    {
        const string emulator = @"J:\Emulator\emulator.exe";
        for (var i = 0; i < 3; i++) _games.Add(Make.ManualGame(0, "Rom " + i) with { LaunchTarget = emulator });
        Look(6, emulator, Program);
        Look(1);
        Assert.Equal((1L, 75L), (Assert.Single(_sessions.List()).GameId, _sessions.List()[0].Seconds));
    }

    [Fact]
    public void A_hidden_game_has_hours_but_no_sessions()
    {
        // Such as a program of Steam that is always open.
        _games.Modify(1, g => g with { IsHidden = true });
        Look(6, Program);
        Look(1);
        Assert.Empty(_sessions.List());
        Assert.Equal(175, Seconds());
    }

    [Fact]
    public void One_given_to_another_game_does_not_take_the_time_that_follows()
    {
        Look(5, Program);
        var moved = _sessions.Get(1)! with { GameId = 2 };
        _sessions.Update(moved);
        Look(5, Program);
        _controller.Stop();
        Assert.Equal([moved], _sessions.List());
    }

    [Fact]
    public void A_session_that_could_not_be_saved_is_saved_later_and_the_hours_do_not_wait()
    {
        _sessions.Failure = new InvalidOperationException();
        Look(6, Program);
        Look(1);
        Assert.Equal((175L, 1), (Seconds(), _errors.Count));
        _sessions.Failure = null;
        Look(2);
        Assert.Equal(75, Assert.Single(_sessions.List()).Seconds);
        Assert.Equal(175, Seconds());
    }

    [Fact]
    public void Failing_hours_do_not_stop_the_sessions()
    {
        _games.Failure = _ => new InvalidOperationException();
        Look(6, Program);
        Assert.Equal(60, Assert.Single(_sessions.List()).Seconds);
    }

    [Fact]
    public void Deleting_the_one_in_progress_or_its_game_is_not_an_error()
    {
        Look(5, Program);
        _sessions.Delete(1);
        Look(5, Program);
        Assert.Empty(_sessions.List());
        _games.Delete(1);
        _controller.Stop();
        Assert.Empty(_sessions.List());
        Assert.Empty(_errors);
    }

    [Fact]
    public void Stopping_saves_the_session_before_the_observers_would_know()
    {
        long? seen = null;
        _controller.GamesObserved += (games, _) => seen = games.Count == 0 ? _sessions.List().Sum(s => s.Seconds) : null;
        Look(6, Program);
        Look(1);
        Assert.Equal(75, seen);
        Look(6, Program);
        _controller.Stop();
        Assert.Equal(150, _sessions.List().Sum(s => s.Seconds));
    }
}
