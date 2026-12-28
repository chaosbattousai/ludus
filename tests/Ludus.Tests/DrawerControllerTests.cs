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
        public event Action<Game>? FavoriteRequested;
        public event Action? FavoritesFilterRequested;
        public event Action<GameOrder>? OrderRequested;
        public event Action? RandomRequested;
        public event Action<int>? WeekRequested;
        public event Action<Game>? PickAccepted;
        public event Action? FiltersCleared;
        public event Action? AllRequested;
        public event Action<long>? TagFilterRequested;
        public event Action<Game>? TagsRequested;
        public event Action<Game, long, bool>? TagDecided;
        public event Action<Game, string>? TagCreated;
        public event Action? MenuOpened;
        public event Action? MenuClosed;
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
        public DrawerTools? Tools { get; private set; }
        public List<string> Picks { get; } = [];
        public Game? Pick { get; private set; }
        public bool PickHasOthers { get; private set; }
        public string[] PickTags { get; private set; } = [];
        public DrawerTag[] Menu { get; private set; } = [];
        public string? TagError { get; private set; }
        public int TagNamesClosed { get; private set; }

        /// <summary>The tags of the filters, with an asterisk in the active ones.</summary>
        public string Row => string.Join(" ", Tools!.Tags.Select(t => t.Title + (t.IsOn ? "*" : "")));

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

        public void ShowTools(DrawerTools tools) => Tools = tools;
        public void ShowPick(DrawerItem item, IReadOnlyList<string> tags, bool hasOthers)
        {
            PickTags = [.. tags];
            Picks.Add(item.Game.Name);
            (Pick, PickHasOthers) = (item.Game, hasOthers);
        }

        public void ClosePick() => (Pick, Week) = (null, null);
        public (PlayWeek Week, bool HasEarlier, bool HasLater)? Week { get; private set; }
        public void ShowWeek(PlayWeek week, DateTime today, bool hasEarlier, bool hasLater) => Week = (week, hasEarlier, hasLater);
        public void MoveWeek(int weeks) => WeekRequested?.Invoke(weeks);
        public void ShowTagsOf(Game game, IReadOnlyList<DrawerTag> tags) => Menu = [.. tags];
        public void ShowTagError(string message) => TagError = message;
        public void CloseTagName() => TagNamesClosed++;
        public int MenusClosed { get; private set; }
        public void CloseMenus()
        {
            MenusClosed++;
            MenuClosed?.Invoke();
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
        public void Favorite(Game game) => FavoriteRequested?.Invoke(game);
        public void FilterFavorites() => FavoritesFilterRequested?.Invoke();
        public void Sort(GameOrder order) => OrderRequested?.Invoke(order);
        public void Random() => RandomRequested?.Invoke();
        public void PlayPick() => PickAccepted?.Invoke(Pick!);
        public void ShowAll() => AllRequested?.Invoke();
        public void FilterTag(long id) => TagFilterRequested?.Invoke(id);
        public void OpenMenu() => MenuOpened?.Invoke();
        public void OpenTags(Game game) => TagsRequested?.Invoke(game);
        public void Decide(Game game, long tag, bool isOn) => TagDecided?.Invoke(game, tag, isOn);
        public void CreateTag(Game game, string name) => TagCreated?.Invoke(game, name);
        public void CloseMenu() => MenuClosed?.Invoke();
        public void ClearFilters() { Query = ""; FiltersCleared?.Invoke(); }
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
    private readonly FakeSessions _sessions = new();
    private readonly FakeLauncher _launcher = new();
    private readonly FakePins _pins = new();
    private readonly FakeSettings _settings = new();
    private readonly List<Exception> _errors = [];
    private readonly FakeGames _games = new(
        Make.ManualGame(1, "Alpha"), Make.ManualGame(2, "Beta"), Make.ManualGame(3, "Secret", nsfw: true), Make.ManualGame(4, "Secret Too", nsfw: true));
    private readonly FakeTags _tags = new(new Tag(1, "racing", "", [699]), new Tag(2, "action", "", [19]), new Tag(3, null, "Mine", []));
    private readonly NsfwLock _lock;
    private readonly DrawerController _controller;

    public DrawerControllerTests()
    {
        var clock = new FakeClock(Now);
        _lock = new NsfwLock(_pins, _settings, clock);
        _controller = new DrawerController(_view, () => default, _games, new FakePlatforms(Make.Steam, Make.None), new FakeFolders(_games),
            _settings, _tags, _sessions, _lock, _sync, _launcher, file => @"C:\covers\" + file, clock, action => action(), _errors.Add);
    }

    [Fact]
    public async Task The_bar_can_shrink_before_opening_and_restore_on_dismissal()
    {
        List<bool> changes = [];
        _controller.OpenChanged += open =>
        {
            Assert.False(_view.IsOpen);
            changes.Add(open);
        };
        _controller.Toggle();
        _view.Dismiss();
        Assert.Equal([true, false], changes);
        _sync.End();
        await _controller.Syncing;
    }

    [Fact]
    public void The_week_moves_between_the_first_session_and_today()
    {
        var start = PlayWeek.StartOf(Now, System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);
        var game = _games.List().First(g => !g.IsNsfw).Id;
        _sessions.Add(new PlaySession(0, game, start, start.AddHours(1), 3600));
        _sessions.Add(new PlaySession(0, game, start.AddDays(-10), start.AddDays(-9), 60));
        _controller.Toggle();
        _view.MoveWeek(0);
        Assert.Equal((start, 3600L, true, false), (_view.Week!.Value.Week.Start, _view.Week.Value.Week.Seconds, _view.Week.Value.HasEarlier, _view.Week.Value.HasLater));
        _view.MoveWeek(-1);
        _view.MoveWeek(-1);
        Assert.Equal((start.AddDays(-14), 60L, false, true), (_view.Week.Value.Week.Start, _view.Week.Value.Week.Seconds, _view.Week.Value.HasEarlier, _view.Week.Value.HasLater));
        _view.MoveWeek(0);
        Assert.Equal(start, _view.Week.Value.Week.Start);
    }

    [Fact]
    public void The_week_has_the_private_games_only_with_the_lock_open()
    {
        var secret = _games.Add(Make.ManualGame(0, "Very secret", nsfw: true));
        _sessions.Add(new PlaySession(0, secret, Now.AddHours(-1), Now, 3600));
        _controller.Toggle();
        _view.MoveWeek(0);
        Assert.Equal((0L, 0, false), (_view.Week!.Value.Week.Seconds, _view.Week.Value.Week.Games.Count, _view.Week.Value.HasEarlier));
        _view.Dismiss();
        OpenUnlocked();
        _view.MoveWeek(0);
        Assert.Equal("Very secret", Assert.Single(_view.Week.Value.Week.Games).Game.Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_week_closes_when_one_of_its_games_may_not_be_named_any_more(bool withMenu)
    {
        _sessions.Add(new PlaySession(0, 1, Now.AddHours(-1), Now, 3600));
        _controller.Toggle();
        _view.MoveWeek(0);
        if (withMenu) _view.OpenMenu();
        _games.Modify(2, g => g with { IsNsfw = true });
        _sync.OnChange!();
        Assert.NotNull(_view.Week);
        _games.Modify(1, g => g with { IsNsfw = true });
        _sync.OnChange!();
        Assert.Null(_view.Week);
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

    [Fact]
    public void A_favorite_goes_first_and_the_mark_can_be_taken_off()
    {
        _controller.Toggle();
        _view.Favorite(Stored(2));
        Assert.True(Stored(2).IsFavorite);
        Assert.Equal(["Beta", "Alpha"], _view.Names);
        _view.Favorite(Stored(2));
        Assert.False(Stored(2).IsFavorite);
        Assert.Equal(["Alpha", "Beta"], _view.Names);
    }

    [Fact]
    public void The_filter_of_favorites_is_offered_only_when_there_are()
    {
        _controller.Toggle();
        Assert.False(_view.Tools!.HasFavorites);
        _view.Favorite(Stored(2));
        Assert.True(_view.Tools!.HasFavorites);
        _view.FilterFavorites();
        Assert.True(_view.Tools!.OnlyFavorites);
        Assert.Equal(["Beta"], _view.Names);
        Assert.Equal(2, _view.Total);
        _view.FilterFavorites();
        Assert.Equal(["Beta", "Alpha"], _view.Names);
    }

    [Fact]
    public void Taking_off_the_last_favorite_takes_off_the_filter_too()
    {
        _controller.Toggle();
        _view.Favorite(Stored(2));
        _view.FilterFavorites();
        _view.Favorite(Stored(2));
        Assert.Equal((false, false), (_view.Tools!.HasFavorites, _view.Tools.OnlyFavorites));
        Assert.Equal(["Alpha", "Beta"], _view.Names);
    }

    [Fact]
    public void Closing_forgets_the_filter()
    {
        _controller.Toggle();
        _view.Favorite(Stored(2));
        _view.FilterFavorites();
        _controller.Toggle();
        _controller.Toggle();
        Assert.False(_view.Tools!.OnlyFavorites);
        Assert.Equal(["Beta", "Alpha"], _view.Names);
    }

    [Fact]
    public void Nothing_says_that_there_are_NSFW_favorites_while_locked()
    {
        _games.Modify(3, g => g with { IsFavorite = true });
        OpenUnlocked();
        Assert.True(_view.Tools!.HasFavorites);
        _view.FilterFavorites();
        Assert.Equal(["Secret"], _view.Names);
        _view.SwitchOff();
        Assert.Equal((false, false), (_view.Tools!.HasFavorites, _view.Tools.OnlyFavorites));
        Assert.Equal(["Alpha", "Beta"], _view.Names);
    }

    [Fact]
    public void The_order_chosen_is_used_and_remembered()
    {
        _games.Modify(2, g => g with { LastPlayed = Now, PlaySeconds = 60 });
        _controller.Toggle();
        Assert.Equal(GameOrder.LastPlayed, _view.Tools!.Order);
        Assert.Equal(["Beta", "Alpha"], _view.Names);
        _view.Sort(GameOrder.Name);
        Assert.Equal(["Alpha", "Beta"], _view.Names);
        Assert.Equal(GameOrder.Name, _settings.Get().Order);
        _controller.Toggle();
        _controller.Toggle();
        Assert.Equal(GameOrder.Name, _view.Tools!.Order);
        Assert.Equal(["Alpha", "Beta"], _view.Names);
        _view.Sort(GameOrder.PlayTime);
        Assert.Equal(["Beta", "Alpha"], _view.Names);
    }

    [Fact]
    public void A_random_game_is_shown_without_starting_it_and_another_one_is_never_the_same()
    {
        _controller.Toggle();
        for (var i = 0; i < 6; i++) _view.Random();
        Assert.Empty(_launcher.Launched);
        Assert.Equal(6, _view.Picks.Count);
        Assert.All(_view.Picks.Zip(_view.Picks.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
        Assert.DoesNotContain(_view.Picks, name => name.StartsWith("Secret"));
    }

    [Fact]
    public void A_random_game_comes_from_the_ones_being_shown()
    {
        _controller.Toggle();
        _view.Type("bet");
        _view.Random();
        _view.Random();
        Assert.Equal(["Beta", "Beta"], _view.Picks);
        Assert.False(_view.PickHasOthers);
        _view.Type("nothing like this");
        _view.Random();
        Assert.Equal(2, _view.Picks.Count);
        _view.Type("");
        _view.Random();
        Assert.True(_view.PickHasOthers);
    }

    [Fact]
    public void Playing_the_random_game_starts_it_like_any_other()
    {
        _controller.Toggle();
        _view.Type("bet");
        _view.Random();
        _view.PlayPick();
        Assert.Equal(["Beta"], _launcher.Launched);
        Assert.False(_view.IsOpen);
        Assert.Equal(Now, Stored(2).LastPlayed);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public void A_random_game_that_may_no_longer_be_shown_is_not_started(bool installed, bool hidden, bool nsfw)
    {
        _controller.Toggle();
        _view.Type("bet");
        _view.Random();
        // Changed by something else, without telling the drawer.
        _games.Modify(2, g => g with { IsInstalled = installed, IsHidden = hidden, IsNsfw = nsfw });
        _view.PlayPick();
        Assert.Empty(_launcher.Launched);
        Assert.Null(_view.Pick);
        Assert.True(_view.IsOpen);
        Assert.Empty(_view.Names);
    }

    [Fact]
    public void A_random_game_that_leaves_the_list_during_the_scan_leaves_the_screen()
    {
        _controller.Toggle();
        _view.Type("bet");
        _view.Random();
        _sync.OnChange!();
        Assert.NotNull(_view.Pick);
        _games.Modify(2, g => g with { IsNsfw = true });
        _sync.OnChange!();
        Assert.Null(_view.Pick);
    }

    [Fact]
    public void A_random_game_is_taken_from_what_is_known_now()
    {
        _controller.Toggle();
        // Marked by the scan, which has not told the drawer yet.
        _games.Modify(2, g => g with { IsNsfw = true });
        for (var i = 0; i < 4; i++) _view.Random();
        Assert.All(_view.Picks, name => Assert.Equal("Alpha", name));
        Assert.Equal(["Alpha"], _view.Names);
    }

    [Fact]
    public void Closing_the_lock_takes_a_NSFW_random_game_off_the_screen()
    {
        OpenUnlocked();
        _view.Random();
        Assert.StartsWith("Secret", _view.Pick!.Name);
        _view.SwitchOff();
        Assert.Null(_view.Pick);
    }

    [Fact]
    public void Clearing_the_filters_shows_every_game_again()
    {
        _controller.Toggle();
        _view.Favorite(Stored(2));
        _view.FilterFavorites();
        _view.Type("alp");
        Assert.Empty(_view.Names);
        _view.ClearFilters();
        Assert.False(_view.Tools!.OnlyFavorites);
        Assert.Equal(["Beta", "Alpha"], _view.Names);
    }

    private void Put(long game, params long[] tags)
    {
        foreach (var tag in tags) _tags.Decide(new TagDecision(game, tag, true));
    }

    [Fact]
    public void The_tags_of_the_games_shown_are_offered_the_most_used_first()
    {
        Put(1, 1);
        Put(2, 1, 2);
        _controller.Toggle();
        Assert.Equal("Carreras Acción", _view.Row);
        Put(1, 2);
        _sync.OnChange!();
        Assert.Equal("Acción Carreras", _view.Row);
    }

    [Fact]
    public void Several_tags_leave_the_games_that_have_them_all()
    {
        Put(1, 1);
        Put(2, 1, 2);
        _controller.Toggle();
        _view.FilterTag(1);
        Assert.Equal(["Alpha", "Beta"], _view.Names);
        _view.FilterTag(2);
        Assert.Equal(["Beta"], _view.Names);
        Assert.Equal("Carreras* Acción*", _view.Row);
        Assert.Equal(2, _view.Total);
        _view.Type("alp");
        Assert.Empty(_view.Names);
        _view.Type("");
        _view.FilterTag(1);
        Assert.Equal("Carreras Acción*", _view.Row);
        Assert.Equal(["Beta"], _view.Names);
    }

    [Fact]
    public void Tags_and_favorites_narrow_together()
    {
        Put(1, 1);
        Put(2, 1);
        _games.Modify(2, g => g with { IsFavorite = true });
        _controller.Toggle();
        _view.FilterTag(1);
        _view.FilterFavorites();
        Assert.Equal(["Beta"], _view.Names);
    }

    [Fact]
    public void What_Steam_says_counts_up_to_the_limit()
    {
        _tags.SaveSteamTags(new GameSteamTags(1, Now, [699, 19]));
        _settings.Save(_settings.Get() with { SteamTagLimit = 1 });
        _controller.Toggle();
        Assert.Equal("Carreras", _view.Row);
    }

    [Fact]
    public void All_takes_off_the_filters_and_keeps_the_text()
    {
        Put(2, 1);
        _controller.Toggle();
        _view.FilterTag(1);
        _view.Type("alp");
        _view.ShowAll();
        Assert.Equal("Carreras", _view.Row);
        Assert.Equal(["Alpha"], _view.Names);
    }

    [Fact]
    public void Clearing_and_closing_forget_the_tags()
    {
        Put(2, 1);
        _controller.Toggle();
        _view.FilterTag(1);
        _view.ClearFilters();
        Assert.Equal(["Alpha", "Beta"], _view.Names);
        _view.FilterTag(1);
        _controller.Toggle();
        _controller.Toggle();
        Assert.Equal("Carreras", _view.Row);
        Assert.Equal(["Alpha", "Beta"], _view.Names);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public void A_filter_goes_away_with_its_last_game(bool installed, bool hidden, bool nsfw)
    {
        Put(2, 1);
        _controller.Toggle();
        _view.FilterTag(1);
        _games.Modify(2, g => g with { IsInstalled = installed, IsHidden = hidden, IsNsfw = nsfw });
        _sync.OnChange!();
        Assert.Equal("", _view.Row);
        Assert.Equal(["Alpha"], _view.Names);
    }

    [Fact]
    public void A_filter_that_is_not_offered_is_not_put()
    {
        _controller.Toggle();
        _view.FilterTag(1);
        Assert.Equal(["Alpha", "Beta"], _view.Names);
    }

    [Fact]
    public void The_tags_of_NSFW_games_are_only_seen_with_the_list_open()
    {
        Put(1, 1);
        Put(3, 2, 3);
        OpenUnlocked();
        Assert.Equal("Acción Mine", _view.Row);
        _view.FilterTag(3);
        Assert.Equal(["Secret"], _view.Names);
        _view.OpenTags(Stored(3));
        Assert.Equal([new DrawerTag(2, "Acción", true), new DrawerTag(1, "Carreras", false), new DrawerTag(3, "Mine", true)], _view.Menu);

        _view.SwitchOff();
        Assert.Equal("Carreras", _view.Row);
        Assert.Equal(["Alpha", "Beta"], _view.Names);
        _view.OpenTags(Stored(1));
        Assert.Equal([new DrawerTag(2, "Acción", false), new DrawerTag(1, "Carreras", true)], _view.Menu);
    }

    [Fact]
    public void Tags_are_put_one_after_another_and_the_list_changes_when_the_menu_closes()
    {
        _controller.Toggle();
        var draws = _view.Draws;
        _view.OpenTags(Stored(1));
        _view.Decide(Stored(1), 1, true);
        _view.Decide(Stored(1), 2, true);
        _view.Decide(Stored(1), 1, false);
        Assert.Equal([new TagDecision(1, 1, false), new TagDecision(1, 2, true)], _tags.Decisions().OrderBy(d => d.TagId));
        Assert.Equal(draws, _view.Draws);
        var told = 0;
        _controller.LibraryChanged += () => told++;
        _view.CloseMenu();
        Assert.Equal("Acción", _view.Row);
        Assert.Equal(1, told);
    }

    [Fact]
    public void Leaving_the_tags_and_coming_back_does_not_lose_what_was_put()
    {
        _controller.Toggle();
        var told = 0;
        _controller.LibraryChanged += () => told++;
        _view.OpenMenu();
        _view.OpenTags(Stored(1));
        _view.Decide(Stored(1), 1, true);
        _view.OpenTags(Stored(1));
        _view.CloseMenu();
        Assert.Equal("Carreras", _view.Row);
        Assert.Equal(1, told);
    }

    [Fact]
    public void A_scan_waits_for_the_menu_to_close()
    {
        _controller.Toggle();
        var draws = _view.Draws;
        _view.OpenMenu();
        _view.Decide(Stored(1), 1, true);
        _games.Modify(2, g => g with { Name = "Beta 2" });
        _sync.OnChange!();
        _sync.End();
        Assert.Equal(draws, _view.Draws);
        _view.CloseMenu();
        Assert.Equal(["Alpha", "Beta 2"], _view.Names);
        Assert.Equal("Carreras", _view.Row);
    }

    [Fact]
    public void A_game_that_becomes_NSFW_does_not_wait_for_the_menu()
    {
        _controller.Toggle();
        _view.OpenMenu();
        _games.Modify(2, g => g with { IsNsfw = true });
        _sync.OnChange!();
        Assert.Equal(["Alpha"], _view.Names);
        Assert.Equal(1, _view.MenusClosed);
        _sync.End();
        Assert.Equal(["Alpha"], _view.Names);
        Assert.Equal(1, _view.MenusClosed);
    }

    [Fact]
    public void A_menu_that_the_drawer_took_with_it_does_not_stop_the_next_drawing()
    {
        _controller.Toggle();
        _view.OpenMenu();
        _controller.Toggle();
        _controller.Toggle();
        _games.Modify(2, g => g with { Name = "Beta 2" });
        _sync.OnChange!();
        Assert.Equal(["Alpha", "Beta 2"], _view.Names);
    }

    [Fact]
    public void A_menu_that_changed_nothing_says_nothing()
    {
        _controller.Toggle();
        var draws = _view.Draws;
        _controller.LibraryChanged += () => Assert.Fail("Nothing changed");
        _view.OpenTags(Stored(1));
        _view.CloseMenu();
        Assert.Equal(draws, _view.Draws);
    }

    [Fact]
    public void A_new_tag_is_created_and_put()
    {
        _controller.Toggle();
        _view.CreateTag(Stored(1), "  Pendientes ");
        var tag = _tags.List().Single(t => t.Name == "Pendientes");
        Assert.Null(tag.Code);
        Assert.Equal([new TagDecision(1, tag.Id, true)], _tags.Decisions());
        Assert.Equal("Pendientes", _view.Row);
        Assert.Equal(1, _view.TagNamesClosed);
    }

    [Theory]
    [InlineData("carreras", 1)]
    [InlineData("MINE", 3)]
    public void A_name_that_exists_puts_that_one(string name, long id)
    {
        _controller.Toggle();
        _view.CreateTag(Stored(1), name);
        Assert.Equal(3, _tags.List().Count);
        Assert.Equal([new TagDecision(1, id, true)], _tags.Decisions());
    }

    [Fact]
    public void A_tag_needs_a_name()
    {
        _controller.Toggle();
        _view.CreateTag(Stored(1), "  ");
        Assert.Equal("Falta el nombre.", _view.TagError);
        Assert.Equal((3, 0), (_tags.List().Count, _view.TagNamesClosed));
    }

    [Fact]
    public void A_random_game_respects_the_tags_and_brings_its_own()
    {
        Put(2, 1, 3, 2);
        _controller.Toggle();
        _view.FilterTag(1);
        for (var i = 0; i < 3; i++) _view.Random();
        Assert.Equal(["Beta", "Beta", "Beta"], _view.Picks);
        Assert.Equal(["Acción", "Carreras", "Mine"], _view.PickTags);
    }

    [Fact]
    public void The_same_tools_are_equal()
    {
        DrawerTools Tools(bool isOn) => new(true, false, GameOrder.Name, [new DrawerTag(1, "One", isOn)]);
        Assert.Equal(Tools(true), Tools(true));
        Assert.NotEqual(Tools(true), Tools(false));
    }
}
