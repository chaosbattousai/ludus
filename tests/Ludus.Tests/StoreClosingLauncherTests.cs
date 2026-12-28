using Ludus.App.Controllers;
using Ludus.Domain;

namespace Ludus.Tests;

public class StoreClosingLauncherTests
{
    private sealed class FakeLauncher(StoreClosingLauncherTests test) : IGameLauncher
    {
        public bool Works { get; set; } = true;

        public bool Launch(Game game)
        {
            test._launches++;
            test._isOpen |= test._opensWindow;
            return Works;
        }
    }

    private sealed class FakeProcesses(StoreClosingLauncherTests test) : IGameProcesses
    {
        public bool IsRunning(string folder)
        {
            if (test._unreadable) throw new System.ComponentModel.Win32Exception();
            if (test._fails) throw new InvalidOperationException();
            test._asked.Add(folder);
            return test._running == folder;
        }
    }

    private sealed class FakeWindows(StoreClosingLauncherTests test) : IStoreWindows
    {
        public bool IsOpen(string program) => test._fails ? throw new InvalidOperationException() : program == "EADesktop.exe" && test._isOpen;

        public void Close(string program)
        {
            test._closed.Add(program);
            test._isOpen = false;
        }
    }

    private const string Fc = @"X:\EA Games\FC 26", F1 = @"X:\EA Games\F1 25";

    private readonly List<string> _asked = [], _closed = [];
    private readonly FakeSettings _settings = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 26, 20, 0, 0));
    private readonly FakeLauncher _inner;
    private readonly StoreClosingLauncher _launcher;
    private readonly List<Exception> _errors = [];
    private Func<bool>? _step;
    private bool _fails, _unreadable;
    private string? _running;
    private bool _isOpen, _opensWindow;
    private int _launches;

    public StoreClosingLauncherTests()
    {
        _inner = new FakeLauncher(this);
        _launcher = new StoreClosingLauncher(
            _inner, _settings, new FakeFolders(new FakeGames(), new LibraryFolder(1, Make.Ea.Id, @"X:\EA Games\", true, true)), new FakePlatforms(Make.Steam, Make.None, Make.Ea),
            new FakeProcesses(this), new FakeWindows(this), new Dictionary<string, string> { ["ea"] = "EADesktop.exe" }, _clock, step => _step = step, _errors.Add);
    }

    private static Game Ea(string folder = "FC 26") =>
        Make.SteamGame(1, folder) with { PlatformId = Make.Ea.Id, FolderName = folder };

    private bool Step(int seconds)
    {
        _clock.Advance(TimeSpan.FromSeconds(seconds));
        return _step?.Invoke() ?? false;
    }

    private void PlayAndQuit(string folder = Fc)
    {
        _running = folder;
        Step(20);
        Step(4000);
        _running = null;
    }

    [Fact]
    public void A_temporary_failure_to_list_processes_does_not_end_the_watch()
    {
        Assert.True(_launcher.Launch(Ea()));
        _running = Fc;
        Assert.True(Step(5));
        _unreadable = true;
        Assert.True(Step(1));
        Assert.Empty(_closed);
        _unreadable = false;
        PlayAndQuit();
        _isOpen = true;
        Step(1);
        Assert.Single(_closed);
    }

    [Fact]
    public void The_window_is_closed_once_when_the_game_ends()
    {
        Assert.True(_launcher.Launch(Ea()));
        PlayAndQuit();
        _isOpen = true;
        Assert.True(Step(1));
        Assert.True(Step(1));
        _isOpen = true;
        Assert.True(Step(1));
        Assert.False(Step(30));
        Assert.Equal(["EADesktop.exe"], _closed);
        Assert.All(_asked, f => Assert.Equal(Fc, f));
    }

    [Fact]
    public void A_window_that_the_launch_itself_opens_is_closed_too()
    {
        _opensWindow = true;
        _launcher.Launch(Ea());
        PlayAndQuit();
        Step(1);
        Assert.Single(_closed);
    }

    [Fact]
    public void A_window_that_was_already_open_is_left_alone()
    {
        _isOpen = true;
        _launcher.Launch(Ea());
        PlayAndQuit();
        Assert.False(Step(1));
        Assert.Empty(_closed);
    }

    [Fact]
    public void Nothing_is_watched_when_the_setting_is_off()
    {
        _settings.Save(FakeSettings.Seed with { CloseStoreWindow = false });
        Assert.True(_launcher.Launch(Ea()));
        Assert.False(Step(1));
        Assert.Empty(_asked);
    }

    [Fact]
    public void Nothing_is_watched_when_the_game_does_not_open()
    {
        _inner.Works = false;
        Assert.False(_launcher.Launch(Ea()));
        Assert.False(Step(1));
        Assert.Empty(_asked);
    }

    [Fact]
    public void Games_of_other_platforms_and_games_without_a_known_folder_only_open()
    {
        Assert.True(_launcher.Launch(Make.SteamGame(1, "Alpha") with { FolderName = "Alpha" }));
        Assert.True(_launcher.Launch(Ea() with { FolderName = null }));
        Assert.True(_launcher.Launch(Ea() with { LibraryFolderId = null }));
        Assert.True(_launcher.Launch(Ea() with { LibraryFolderId = 9 }));
        Assert.Equal(4, _launches);
        Assert.False(Step(1));
    }

    [Fact]
    public void A_game_of_another_store_does_not_end_the_watch()
    {
        _launcher.Launch(Ea());
        _launcher.Launch(Make.SteamGame(1, "Alpha"));
        PlayAndQuit();
        _isOpen = true;
        Step(1);
        Assert.Single(_closed);
    }

    [Fact]
    public void Another_game_of_the_store_replaces_the_watch_and_its_window_is_still_unwanted()
    {
        _launcher.Launch(Ea());
        Step(1);
        var replaced = _step!;
        _isOpen = true;
        _launcher.Launch(Ea("F1 25"));
        Assert.False(replaced());
        PlayAndQuit(F1);
        Step(1);
        Assert.Single(_closed);
    }

    [Fact]
    public void After_a_watch_ends_a_window_that_the_user_keeps_open_is_respected_again()
    {
        _launcher.Launch(Ea());
        PlayAndQuit();
        Step(1);
        Step(30);
        KeepOpenAndPlayAgain();
    }

    [Fact]
    public void A_watch_that_fails_is_over()
    {
        _launcher.Launch(Ea());
        _fails = true;
        Assert.Throws<InvalidOperationException>(() => Step(1));
        _fails = false;
        KeepOpenAndPlayAgain();
    }

    [Fact]
    public void The_game_opens_even_when_the_watch_cannot_be_prepared()
    {
        _fails = true;
        Assert.True(_launcher.Launch(Ea()));
        Assert.Equal(1, _launches);
        Assert.Single(_errors);
        Assert.Null(_step);
    }

    [Fact]
    public void Turning_the_setting_off_while_playing_counts()
    {
        _launcher.Launch(Ea());
        PlayAndQuit();
        _isOpen = true;
        _settings.Save(FakeSettings.Seed with { CloseStoreWindow = false });
        Assert.False(Step(1));
        Assert.Empty(_closed);
    }

    [Fact]
    public void Another_game_that_does_not_open_keeps_the_watch()
    {
        _launcher.Launch(Ea());
        _inner.Works = false;
        _launcher.Launch(Ea("F1 25"));
        PlayAndQuit();
        _isOpen = true;
        Step(1);
        Assert.Single(_closed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_game_that_was_running_when_Ludus_opened_is_watched_too(bool isWindowBehind)
    {
        _running = F1;
        _isOpen = isWindowBehind;
        _launcher.Resume([Make.SteamGame(1, "Alpha"), Ea(), Ea("F1 25")]);
        Assert.Equal(0, _launches);
        PlayAndQuit(F1);
        _isOpen = true;
        Step(1);
        Assert.Single(_closed);
    }

    [Fact]
    public void Nothing_is_watched_when_Ludus_opens_and_no_game_is_running()
    {
        _isOpen = true;
        _launcher.Resume([Ea(), Ea("F1 25")]);
        Assert.Null(_step);
        Assert.Equal([Fc, F1], _asked);
    }

    [Fact]
    public void Nothing_is_resumed_when_the_setting_is_off()
    {
        _settings.Save(FakeSettings.Seed with { CloseStoreWindow = false });
        _running = Fc;
        _launcher.Resume([Ea()]);
        Assert.Null(_step);
    }

    [Fact]
    public void Ludus_opens_even_when_it_cannot_look_for_a_running_game()
    {
        _fails = true;
        _launcher.Resume([Ea()]);
        Assert.Single(_errors);
        Assert.Null(_step);
    }

    private void KeepOpenAndPlayAgain()
    {
        _closed.Clear();
        _isOpen = true;
        _launcher.Launch(Ea());
        PlayAndQuit();
        Step(1);
        Assert.Empty(_closed);
    }
}
