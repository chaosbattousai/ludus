using Ludus.App.Controllers;
using Ludus.App.Interop;
using Ludus.Domain;

namespace Ludus.Tests;

public class DrawerControllerTests
{
    private sealed class FakeDrawer : IDrawerView
    {
        public event Action<Game>? GameChosen;
        public event Action<Game>? HideRequested;
        public event Action<Game>? MarkRequested;
        public event Action<Game>? EditRequested;
        public event Action? QueryChanged;
        public event Action? NsfwRequested;
        public event Action? NsfwDismissed;
        public event Action<string>? PinEntered;
        public event Action? Dismissed;

        public string Query { get; private set; } = "";
        public bool IsOpen { get; private set; }
        public bool JustLostFocus { get; set; }

        public int Opened { get; private set; }
        public int Total { get; private set; }
        public int Draws { get; private set; }
        public string[] Names { get; private set; } = [];
        public PinPrompt? Prompt { get; private set; }
        public string? PinError { get; private set; }
        public bool NsfwOn { get; private set; }
        public bool IsBusy { get; private set; }
        public List<string> Errors { get; } = [];

        public void Open(PixelRect bar, int columns, int total)
        {
            IsOpen = true;
            Opened++;
            Total = total;
        }

        public void ShowGames(IReadOnlyList<DrawerItem> games, int total)
        {
            Assert.True(IsOpen, "Drawn while closed");
            Draws++;
            Names = [.. games.Select(g => g.Game.Name)];
            Total = total;
        }

        public void AskPin(PinPrompt prompt) => (Prompt, PinError) = (prompt, null);
        public void ShowPinError(string message) => PinError = message;
        public void ShowNsfwState(bool isOn) => (NsfwOn, Prompt) = (isOn, null);
        public void ShowError(string message) => Errors.Add(message);
        public void ShowBusy(bool isBusy) => IsBusy = isBusy;

        public void Dismiss()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Query = "";
            Dismissed?.Invoke();
        }

        public void Type(string text) { Query = text; QueryChanged?.Invoke(); }
        public void Pin(string pin) => PinEntered?.Invoke(pin);
        public void SwitchOn() => NsfwRequested?.Invoke();
        public void SwitchOff() => NsfwDismissed?.Invoke();
        public void Choose(Game game) => GameChosen?.Invoke(game);
        public void Hide(Game game) => HideRequested?.Invoke(game);
        public void Mark(Game game) => MarkRequested?.Invoke(game);
        public void Edit(Game game) => EditRequested?.Invoke(game);
    }

    /// <summary>Ends when the test says so.</summary>
    private sealed class FakeSync : ILibrarySync
    {
        private TaskCompletionSource _end = new();
        public int Runs { get; private set; }
        public Action? OnChange { get; private set; }

        public Task Run(Action onChange)
        {
            Runs++;
            OnChange = onChange;
            _end = new TaskCompletionSource();
            return _end.Task;
        }

        public void End() => _end.SetResult();
        public void Fail() => _end.SetException(new InvalidOperationException());
    }

    private sealed class FakeLauncher : IGameLauncher
    {
        public bool Works { get; set; } = true;
        public List<string> Launched { get; } = [];
        public bool Launch(Game game) { Launched.Add(game.Name); return Works; }
    }

    private static readonly DateTime Now = new(2026, 12, 26, 12, 0, 0);

    private readonly FakeDrawer _view = new();
    private readonly FakeSync _sync = new();
    private readonly FakeLauncher _launcher = new();
    private readonly FakePins _pins = new();
    private readonly FakeSettings _settings = new();
    private readonly List<Exception> _errors = [];
    private readonly FakeGames _games = new(
        Make.ManualGame(1, "Alpha"), Make.ManualGame(2, "Beta"), Make.ManualGame(3, "Secret", nsfw: true), Make.ManualGame(4, "Secret Too", nsfw: true));
    private readonly NsfwLock _lock;
    private readonly DrawerController _controller;

    public DrawerControllerTests()
    {
        var clock = new FakeClock(Now);
        _lock = new NsfwLock(_pins, _settings, clock);
        _controller = new DrawerController(_view, () => default, _games, new FakePlatforms(Make.Steam, Make.None), new FakeFolders(_games),
            _settings, _lock, _sync, _launcher, file => @"C:\covers\" + file, clock, action => action(), _errors.Add);
    }

    private Game Stored(long id) => _games.Get(id)!;

    private void OpenUnlocked()
    {
        new NsfwLock(_pins, _settings, new FakeClock(Now)).Create("1234", "1234");
        _controller.Toggle();
        _view.SwitchOn();
        _view.Pin("1234");
    }

    [Fact]
    public async Task It_opens_with_what_is_known_and_refreshes_when_the_scan_ends()
    {
        _controller.Toggle();
        Assert.Equal(["Alpha", "Beta"], _view.Names);
        _games.Add(Make.ManualGame(0, "Gamma"));
        Assert.Equal(["Alpha", "Beta"], _view.Names);
        _sync.End();
        await _controller.Syncing;
        Assert.Equal(["Alpha", "Beta", "Gamma"], _view.Names);
        Assert.Equal(3, _view.Total);
    }

    [Fact]
    public void Each_change_during_the_scan_is_shown_and_nothing_is_drawn_without_one()
    {
        _controller.Toggle();
        var draws = _view.Draws;
        _sync.OnChange!();
        Assert.Equal(draws, _view.Draws);
        _games.Add(Make.ManualGame(0, "Gamma"));
        _sync.OnChange!();
        Assert.Contains("Gamma", _view.Names);
    }

    [Fact]
    public async Task A_scan_that_ends_after_closing_shows_nothing()
    {
        _controller.Toggle();
        _controller.Toggle();
        var draws = _view.Draws;
        _games.Add(Make.ManualGame(0, "Gamma"));
        _sync.End();
        await _controller.Syncing;
        Assert.False(_view.IsOpen);
        Assert.Equal(draws, _view.Draws);
    }

    [Fact]
    public async Task Opening_again_during_a_scan_does_not_start_another()
    {
        _controller.Toggle();
        _controller.Toggle();
        _controller.Toggle();
        Assert.Equal(1, _sync.Runs);
        _sync.End();
        await _controller.Syncing;
        _controller.Toggle();
        _controller.Toggle();
        Assert.Equal(2, _sync.Runs);
    }

    [Fact]
    public async Task A_scan_that_fails_is_logged_and_the_next_one_runs()
    {
        _controller.Toggle();
        _sync.Fail();
        await _controller.Syncing;
        Assert.Single(_errors);
        Assert.Equal(["Alpha", "Beta"], _view.Names);
        _controller.Toggle();
        _controller.Toggle();
        Assert.Equal(2, _sync.Runs);
    }

    [Fact]
    public async Task Starting_updates_with_the_drawer_closed_and_opening_meanwhile_shows_it_is_busy()
    {
        _controller.Start();
        Assert.Equal((1, false), (_sync.Runs, _view.IsOpen));
        _controller.Toggle();
        Assert.Equal((1, true), (_sync.Runs, _view.IsBusy));
        _controller.Toggle();
        _controller.Toggle();
        Assert.Equal((1, true), (_sync.Runs, _view.IsBusy));
        _sync.End();
        await _controller.Syncing;
        Assert.False(_view.IsBusy);
    }

    [Fact]
    public async Task It_is_busy_from_opening_until_the_scan_ends_also_when_it_fails()
    {
        _controller.Toggle();
        Assert.True(_view.IsBusy);
        _sync.Fail();
        await _controller.Syncing;
        Assert.False(_view.IsBusy);
    }

    [Fact]
    public async Task A_scan_that_ended_with_the_drawer_closed_does_not_leave_it_busy()
    {
        _controller.Start();
        _controller.Toggle();
        _controller.Toggle();
        _sync.End();
        await _controller.Syncing;
        Assert.False(_view.IsBusy);
        _controller.Toggle();
        Assert.Equal((2, true), (_sync.Runs, _view.IsBusy));
    }

    [Fact]
    public void Typing_filters_without_changing_the_total()
    {
        _controller.Toggle();
        _view.Type("bet");
        Assert.Equal(["Beta"], _view.Names);
        Assert.Equal(2, _view.Total);
        _view.Type("secret");
        Assert.Empty(_view.Names);
    }

    [Fact]
    public void Without_a_pin_the_switch_asks_for_a_new_one_twice()
    {
        _controller.Toggle();
        _view.SwitchOn();
        Assert.Equal(PinPrompt.New, _view.Prompt);
        _view.Pin("123");
        Assert.Equal("De 4 a 8 dígitos", _view.PinError);
        _view.Pin("1234");
        Assert.Equal(PinPrompt.Repeat, _view.Prompt);
        Assert.Null(_pins.State);
        _view.Pin("9999");
        Assert.Equal((PinPrompt.New, "No coinciden"), (_view.Prompt!.Value, _view.PinError));
        Assert.Null(_pins.State);
        _view.Pin("1234");
        _view.Pin("1234");
        Assert.True(_view.NsfwOn);
        Assert.NotNull(_pins.State);
        Assert.Equal(["Secret", "Secret Too"], _view.Names);
    }

    [Fact]
    public void A_first_pin_left_halfway_starts_over()
    {
        _controller.Toggle();
        _view.SwitchOn();
        _view.Pin("1234");
        _view.Dismiss();
        _controller.Toggle();
        _view.SwitchOn();
        Assert.Equal(PinPrompt.New, _view.Prompt);
        _view.Pin("1234");
        Assert.Equal(PinPrompt.Repeat, _view.Prompt);
    }

    [Fact]
    public void With_a_pin_the_switch_asks_once_and_turning_it_off_asks_nothing()
    {
        OpenUnlocked();
        Assert.True(_view.NsfwOn);
        Assert.Equal(["Secret", "Secret Too"], _view.Names);
        _view.SwitchOff();
        Assert.False(_view.NsfwOn);
        Assert.Null(_view.Prompt);
        Assert.False(_lock.IsOpen);
        Assert.Equal(["Alpha", "Beta"], _view.Names);
    }

    [Fact]
    public void A_wrong_pin_and_a_blocked_one_say_so_and_show_nothing()
    {
        new NsfwLock(_pins, _settings, new FakeClock(Now)).Create("1234", "1234");
        _controller.Toggle();
        _view.SwitchOn();
        Assert.Equal(PinPrompt.Current, _view.Prompt);
        for (var i = 0; i < 4; i++) _view.Pin("0000");
        Assert.Equal("PIN incorrecto", _view.PinError);
        _view.Pin("0000");
        Assert.Equal("Espera 60 s", _view.PinError);
        _view.Pin("1234");
        Assert.Equal("Espera 60 s", _view.PinError);
        Assert.False(_view.NsfwOn);
        Assert.Equal(["Alpha", "Beta"], _view.Names);
    }

    [Fact]
    public void Closing_locks_and_the_next_time_it_opens_locked()
    {
        OpenUnlocked();
        _controller.Toggle();
        Assert.False(_lock.IsOpen);
        _controller.Toggle();
        Assert.Equal(["Alpha", "Beta"], _view.Names);
    }

    [Fact]
    public void Choosing_a_game_closes_launches_and_saves_when()
    {
        _controller.Toggle();
        _view.Choose(Stored(2));
        Assert.False(_view.IsOpen);
        Assert.Equal(["Beta"], _launcher.Launched);
        Assert.Equal(Now, Stored(2).LastPlayed);
    }

    [Fact]
    public void A_failed_launch_says_so_and_is_not_saved()
    {
        _launcher.Works = false;
        _controller.Toggle();
        _view.Choose(Stored(2));
        Assert.Equal(["No se pudo abrir Beta."], _view.Errors);
        Assert.Null(Stored(2).LastPlayed);
    }

    [Fact]
    public void A_failed_launch_does_not_name_a_nsfw_game_because_closing_locked_the_list()
    {
        _launcher.Works = false;
        OpenUnlocked();
        _view.Choose(Stored(3));
        Assert.Equal(["No se pudo abrir el juego."], _view.Errors);
    }

    [Fact]
    public void Hiding_and_marking_take_the_game_off_the_list_at_once()
    {
        _controller.Toggle();
        _view.Hide(Stored(1));
        Assert.Equal(["Beta"], _view.Names);
        Assert.True(Stored(1).IsHidden);
        _view.Mark(Stored(2));
        Assert.Empty(_view.Names);
        Assert.True(Stored(2) is { IsNsfw: true, IsNsfwDecided: true });
    }

    [Fact]
    public async Task Other_screens_are_told_about_every_change_even_with_the_drawer_closed()
    {
        var told = 0;
        _controller.LibraryChanged += () => told++;
        _controller.Toggle();
        _view.Mark(Stored(2));
        Assert.Equal(1, told);
        _controller.Toggle();
        _sync.OnChange!();
        Assert.Equal(2, told);
        _sync.End();
        await _controller.Syncing;
        Assert.Equal(3, told);
    }

    [Fact]
    public void Removing_the_mark_needs_the_open_lock()
    {
        OpenUnlocked();
        var secret = Stored(3);
        _view.Mark(secret);
        Assert.Equal(["Secret Too"], _view.Names);
        Assert.True(Stored(3) is { IsNsfw: false, IsNsfwDecided: true });
        _view.SwitchOff();
        _view.Mark(Stored(4));
        Assert.True(Stored(4).IsNsfw);
    }

    [Fact]
    public void The_click_that_closed_it_does_not_open_it_again()
    {
        _controller.Toggle();
        _view.Dismiss();
        _view.JustLostFocus = true;
        _controller.Toggle();
        Assert.False(_view.IsOpen);
        _view.JustLostFocus = false;
        _controller.Toggle();
        Assert.True(_view.IsOpen);
    }

    [Fact]
    public void Editing_closes_the_drawer_and_passes_the_game_on()
    {
        Game? edited = null;
        _controller.EditRequested += game => edited = game;
        _controller.Toggle();
        _view.Edit(Stored(2));
        Assert.False(_view.IsOpen);
        Assert.Equal("Beta", edited?.Name);
    }
}
