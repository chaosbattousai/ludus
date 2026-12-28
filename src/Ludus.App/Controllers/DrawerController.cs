using System.Globalization;
using Ludus.App.Interop;
using Ludus.Domain;

namespace Ludus.App.Controllers;

/// <summary>Opens the drawer, keeps its list right and does what is asked from it.</summary>
public class DrawerController
{
    private readonly IDrawerView _drawer;
    private readonly Func<PixelRect> _barArea;
    private readonly IGameRepository _games;
    private readonly IPlatformRepository _platforms;
    private readonly ILibraryFolderRepository _folders;
    private readonly ISettingsRepository _settings;
    private readonly ITagRepository _tags;
    private readonly IPlaySessionRepository _sessions;
    private readonly NsfwLock _lock;
    private readonly ILibrarySync _sync;
    private readonly IGameLauncher _launcher;
    private readonly Func<string, string> _coverPath;
    private readonly TimeProvider _clock;
    private readonly Action<Action> _onUi;
    private readonly Action<Exception> _logError;

    private IReadOnlyList<Game> _known = [];
    private IReadOnlyList<Platform> _knownPlatforms = [];
    private IReadOnlyList<LibraryFolder> _knownFolders = [];
    private IReadOnlyList<Tag> _knownTags = [];
    private IReadOnlyDictionary<long, IReadOnlySet<long>> _tagsOf = new Dictionary<long, IReadOnlySet<long>>();
    private IReadOnlyList<DrawerItem> _shown = [];
    private int _shownTotal;
    private DrawerTools? _shownTools;
    private bool _onlyFavorites, _isMenuOpen, _isDrawingPending;
    private readonly HashSet<long> _wantedTags = [];
    private long? _picked;
    private DateTime _week;
    // The ones that the week on the screen names.
    private IReadOnlyList<long> _weekGames = [];
    private string? _newPin;
    private int _run;

    /// <param name="onUi">Runs an action in the thread of the views.</param>
    public DrawerController(
        IDrawerView drawer, Func<PixelRect> barArea, IGameRepository games, IPlatformRepository platforms,
        ILibraryFolderRepository folders, ISettingsRepository settings, ITagRepository tags, IPlaySessionRepository sessions, NsfwLock nsfwLock,
        ILibrarySync sync, IGameLauncher launcher, Func<string, string> coverPath, TimeProvider clock, Action<Action> onUi, Action<Exception> logError)
    {
        (_drawer, _barArea, _games, _platforms, _folders, _settings, _tags, _sessions) =
            (drawer, barArea, games, platforms, folders, settings, tags, sessions);
        (_lock, _sync, _launcher, _coverPath, _clock, _onUi, _logError) = (nsfwLock, sync, launcher, coverPath, clock, onUi, logError);

        drawer.QueryChanged += Draw;
        drawer.GameChosen += Launch;
        drawer.HideRequested += game => Change(game, g => g with { IsHidden = true });
        drawer.MarkRequested += ToggleMark;
        drawer.EditRequested += Edit;
        drawer.FavoriteRequested += game => Change(game, g => g with { IsFavorite = !game.IsFavorite });
        drawer.FavoritesFilterRequested += () =>
        {
            _onlyFavorites = !_onlyFavorites;
            Draw();
        };
        drawer.OrderRequested += Sort;
        drawer.RandomRequested += Pick;
        drawer.WeekRequested += ShowWeek;
        drawer.PickAccepted += LaunchPick;
        drawer.FiltersCleared += ShowAll;
        drawer.AllRequested += ShowAll;
        drawer.TagFilterRequested += id =>
        {
            if (!_wantedTags.Remove(id)) _wantedTags.Add(id);
            Draw();
        };
        drawer.TagsRequested += ShowTagsOf;
        drawer.TagDecided += (game, id, isOn) =>
        {
            _tags.Decide(new TagDecision(game.Id, id, isOn));
            _isDrawingPending = true;
        };
        drawer.MenuOpened += () => _isMenuOpen = true;
        drawer.MenuClosed += () =>
        {
            _isMenuOpen = false;
            if (!_isDrawingPending) return;
            _isDrawingPending = false;
            Refresh();
        };
        drawer.TagCreated += CreateTag;
        drawer.NsfwRequested += AskPin;
        drawer.NsfwDismissed += Lock;
        drawer.PinEntered += EnterPin;
        drawer.Dismissed += Forget;
    }

    public event Action<Game>? EditRequested;

    /// <summary>Something in the database changed from here, even with the drawer closed.</summary>
    public event Action? LibraryChanged;
    public event Action<bool>? OpenChanged;

    /// <summary>The scan in progress, or the last one.</summary>
    internal Task Syncing { get; private set; } = Task.CompletedTask;

    /// <summary>Brings the games up to date, so that the drawer is right the first time it opens.</summary>
    public void Start() => Update();

    public void Toggle()
    {
        if (_drawer.IsOpen)
        {
            _drawer.Dismiss();
            return;
        }

        if (_drawer.JustLostFocus) return;
        Load();
        _drawer.ShowTools(Tools(Filter("")));
        OpenChanged?.Invoke(true);
        _drawer.Open(_barArea(), _settings.Get().Columns, Filter("").Count);
        Draw(always: true);
        // The one in progress also draws when it ends, whether or not the drawer was closed in between.
        Update();
        _drawer.ShowBusy(true);
    }

    private void Update()
    {
        if (Syncing.IsCompleted) Syncing = Sync(++_run);
    }

    private async Task Sync(int run)
    {
        try
        {
            await _sync.Run(() => _onUi(Refresh));
        }
        catch (Exception ex)
        {
            _logError(ex);
        }

        _onUi(() =>
        {
            Refresh();
            // This may wait its turn until after the next one began.
            if (run == _run) _drawer.ShowBusy(false);
        });
    }

    private void Refresh()
    {
        Reload();
        LibraryChanged?.Invoke();
    }

    private void Reload()
    {
        if (!_drawer.IsOpen) return;
        Load();
        var nameable = GameFilter.ForWeek(_known, _knownPlatforms, _knownFolders, _lock.IsOpen).Select(g => g.Id).ToHashSet();
        if (!_weekGames.All(nameable.Contains))
        {
            _weekGames = [];
            _drawer.ClosePick();
        }

        if (_isMenuOpen)
        {
            var listed = Filter("").Select(g => g.Id).ToHashSet();
            if (_shown.All(i => listed.Contains(i.Game.Id)))
            {
                _isDrawingPending = true;
                return;
            }

            // It may be NSFW now, and that cannot wait.
            _isMenuOpen = false;
            _drawer.CloseMenus();
        }

        Draw(always: false);
    }

    private void Load()
    {
        (_known, _knownPlatforms, _knownFolders) = (_games.List(), _platforms.List(), _folders.List());
        LoadTags();
    }

    private void LoadTags()
    {
        _knownTags = _tags.List();
        _tagsOf = TagRules.OfGames(_knownTags, _tags.SteamTagsOfGames(), _tags.Decisions(), _settings.Get().SteamTagLimit);
    }

    private bool Has(Game game, long tagId) => _tagsOf.TryGetValue(game.Id, out var own) && own.Contains(tagId);

    private IReadOnlyList<Game> Filter(string query, bool onlyFavorites = false, TagFilter? tags = null) =>
        GameFilter.ForDrawer(_known, _knownPlatforms, _knownFolders, query, _lock.IsOpen, _settings.Get().Order, onlyFavorites, tags);

    /// <param name="all">The games that can be shown, so the tags that only the rest have are never offered.</param>
    private DrawerTools Tools(IReadOnlyList<Game> all) => new(
        all.Any(g => g.IsFavorite), _onlyFavorites, _settings.Get().Order,
        _knownTags
            .Select(t => (Tag: new DrawerTag(t.Id, t.Title, _wantedTags.Contains(t.Id)), Uses: all.Count(g => Has(g, t.Id))))
            .Where(t => t.Uses > 0)
            .OrderByDescending(t => t.Uses)
            .ThenBy(t => t.Tag.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(t => t.Tag)
            .ToList());

    private DrawerItem ToItem(Game game) => new(
        game, _knownPlatforms.First(p => p.Id == game.PlatformId).Code, game.CoverFile is { } file ? _coverPath(file) : null);

    private void Draw() => Draw(always: true);

    /// <param name="always">False to leave the screen alone when it would show the same.</param>
    private void Draw(bool always)
    {
        if (!_drawer.IsOpen) return;
        var all = Filter("");
        // It was hidden, marked or uninstalled while it was being offered.
        if (_picked is { } picked && all.All(g => g.Id != picked)) _drawer.ClosePick();
        // Without games of its own a filter has no button to take it off.
        _onlyFavorites &= all.Any(g => g.IsFavorite);
        _wantedTags.RemoveWhere(id => !all.Any(g => Has(g, id)));
        var tools = Tools(all);
        var items = Filter(_drawer.Query, _onlyFavorites, new TagFilter(_tagsOf, _wantedTags)).Select(ToItem).ToList();
        if (!always && all.Count == _shownTotal && tools == _shownTools && items.SequenceEqual(_shown)) return;
        (_shown, _shownTotal, _shownTools) = (items, all.Count, tools);
        _drawer.ShowTools(tools);
        _drawer.ShowGames(items, all.Count);
    }

    private void ShowAll()
    {
        _onlyFavorites = false;
        _wantedTags.Clear();
        Draw();
    }

    private void ShowTagsOf(Game game)
    {
        LoadTags();
        _drawer.ShowTagsOf(game, [.. TagRules.Visible(_knownTags, _tagsOf, _known, _lock.IsOpen).Select(t => new DrawerTag(t.Id, t.Title, Has(game, t.Id)))]);
    }

    /// <summary>Creates a tag, or takes the one with that name, and puts it on the game.</summary>
    private void CreateTag(Game game, string name)
    {
        var clean = name.Trim();
        if (clean.Length == 0)
        {
            _drawer.ShowTagError(EditRules.NameMissing);
            return;
        }

        var known = _tags.List().FirstOrDefault(t => string.Equals(t.Title, clean, StringComparison.CurrentCultureIgnoreCase));
        _tags.Decide(new TagDecision(game.Id, known?.Id ?? _tags.Add(new Tag(0, null, clean, [])), true));
        _drawer.CloseTagName();
        Refresh();
    }

    private void Sort(GameOrder order)
    {
        _settings.Save(_settings.Get() with { Order = order });
        Draw();
    }

    /// <summary>One of the games being shown, and not the same twice in a row.</summary>
    private void Pick()
    {
        Reload();
        var others = _shown.Where(i => i.Game.Id != _picked).ToList();
        var choices = others.Count > 0 ? others : _shown;
        if (choices.Count == 0) return;
        var item = choices[Random.Shared.Next(choices.Count)];
        _picked = item.Game.Id;
        _weekGames = [];
        var titles = _knownTags.Where(t => Has(item.Game, t.Id)).Select(t => t.Title).Order(StringComparer.CurrentCultureIgnoreCase).ToList();
        _drawer.ShowPick(item, titles, _shown.Count > 1);
    }

    private void ShowWeek(int move)
    {
        var today = _clock.GetLocalNow().DateTime.Date;
        var current = PlayWeek.StartOf(today, CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);
        _week = move == 0 ? current : _week.AddDays(7 * move);
        var games = GameFilter.ForWeek(_games.List(), _platforms.List(), _folders.List(), _lock.IsOpen);
        var ids = games.Select(g => g.Id).ToHashSet();
        var sessions = _sessions.List().Where(s => ids.Contains(s.GameId)).ToList();
        var week = PlayWeek.Of(_week, sessions, games);
        _weekGames = [.. week.Games.Select(g => g.Game.Id)];
        _drawer.ShowWeek(week, today, sessions.Any(s => s.StartedAt < _week), _week < current);
    }

    /// <summary>The offer may have been on the screen for a while, so it is checked again.</summary>
    private void LaunchPick(Game game)
    {
        Reload();
        if (Filter("").FirstOrDefault(g => g.Id == game.Id) is { } current) Launch(current);
    }

    private void Launch(Game game)
    {
        _drawer.Dismiss();
        if (_launcher.Launch(game))
        {
            _games.Modify(game.Id, g => g with { LastPlayed = _clock.GetLocalNow().DateTime });
            return;
        }

        // Closing locked the list, so from here a NSFW game has no name.
        _drawer.ShowError(game.IsNsfw ? Texts.Get("drawer.hidden_game_not_opened") : Texts.Format("drawer.game_not_opened", game.Name));
    }

    private void Edit(Game game)
    {
        _drawer.Dismiss();
        EditRequested?.Invoke(game);
    }

    private void ToggleMark(Game game)
    {
        if (game.IsNsfw && !_lock.IsOpen) return;
        Change(game, g => g with { IsNsfw = !game.IsNsfw, IsNsfwDecided = true });
    }

    private void Change(Game game, Func<Game, Game> change)
    {
        _games.Modify(game.Id, change);
        Refresh();
    }

    private void AskPin()
    {
        _newPin = null;
        _drawer.AskPin(_lock.HasPin ? PinPrompt.Current : PinPrompt.New);
    }

    private void EnterPin(string pin)
    {
        if (!_lock.HasPin)
        {
            CreatePin(pin);
            return;
        }

        if (PinController.Message(_lock.Open(pin), _lock) is { } message) _drawer.ShowPinError(message);
        else ShowNsfw();
    }

    private void CreatePin(string pin)
    {
        if (_newPin is null)
        {
            if (!NsfwLock.IsValidPin(pin))
            {
                _drawer.ShowPinError(PinController.Message(PinResult.Invalid, _lock)!);
                return;
            }

            _newPin = pin;
            _drawer.AskPin(PinPrompt.Repeat);
            return;
        }

        if (_lock.Create(_newPin, pin) == PinResult.Ok)
        {
            ShowNsfw();
            return;
        }

        AskPin();
        _drawer.ShowPinError(Texts.Get("pin.mismatch"));
    }

    private void ShowNsfw()
    {
        _newPin = null;
        _drawer.ShowNsfwState(true);
        Draw();
    }

    private void Lock()
    {
        _lock.Close();
        _newPin = null;
        _drawer.ShowNsfwState(false);
        Draw();
    }

    private void Forget()
    {
        _lock.Close();
        _newPin = null;
        _shown = [];
        _onlyFavorites = false;
        _wantedTags.Clear();
        _isMenuOpen = false;
        _picked = null;
        _weekGames = [];
        OpenChanged?.Invoke(false);
    }
}
