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
    private IReadOnlyList<DrawerItem> _shown = [];
    private int _shownTotal;
    private string? _newPin;
    private int _run;

    /// <param name="onUi">Runs an action in the thread of the views.</param>
    public DrawerController(
        IDrawerView drawer, Func<PixelRect> barArea, IGameRepository games, IPlatformRepository platforms,
        ILibraryFolderRepository folders, ISettingsRepository settings, NsfwLock nsfwLock, ILibrarySync sync,
        IGameLauncher launcher, Func<string, string> coverPath, TimeProvider clock, Action<Action> onUi, Action<Exception> logError)
    {
        (_drawer, _barArea, _games, _platforms, _folders, _settings) = (drawer, barArea, games, platforms, folders, settings);
        (_lock, _sync, _launcher, _coverPath, _clock, _onUi, _logError) = (nsfwLock, sync, launcher, coverPath, clock, onUi, logError);

        drawer.QueryChanged += Draw;
        drawer.GameChosen += Launch;
        drawer.HideRequested += game => Change(game, g => g with { IsHidden = true });
        drawer.MarkRequested += ToggleMark;
        drawer.EditRequested += Edit;
        drawer.NsfwRequested += AskPin;
        drawer.NsfwDismissed += Lock;
        drawer.PinEntered += EnterPin;
        drawer.Dismissed += Forget;
    }

    public event Action<Game>? EditRequested;

    /// <summary>Something in the database changed from here, even with the drawer closed.</summary>
    public event Action? LibraryChanged;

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
        Draw(always: false);
    }

    private void Load() => (_known, _knownPlatforms, _knownFolders) = (_games.List(), _platforms.List(), _folders.List());

    private IReadOnlyList<Game> Filter(string query) =>
        GameFilter.ForDrawer(_known, _knownPlatforms, _knownFolders, query, _lock.IsOpen);

    private void Draw() => Draw(always: true);

    /// <param name="always">False to leave the screen alone when it would show the same.</param>
    private void Draw(bool always)
    {
        if (!_drawer.IsOpen) return;
        var codes = _knownPlatforms.ToDictionary(p => p.Id, p => p.Code);
        var items = Filter(_drawer.Query)
            .Select(g => new DrawerItem(g, codes[g.PlatformId], g.CoverFile is { } file ? _coverPath(file) : null))
            .ToList();
        var total = Filter("").Count;
        if (!always && total == _shownTotal && items.SequenceEqual(_shown)) return;
        (_shown, _shownTotal) = (items, total);
        _drawer.ShowGames(items, total);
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
    }
}
