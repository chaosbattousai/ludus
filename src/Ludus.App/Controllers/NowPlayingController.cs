using Ludus.Domain;

namespace Ludus.App.Controllers;

public interface INowPlayingView
{
    event Action? ModeToggleRequested;
    event Action? ClockTick;
    void ShowNowPlaying(Game? game, string? coverPath, bool compact);
    void ShowElapsed(TimeSpan elapsed);
}

/// <summary>All calls run on the UI thread. Only duration changes between observations.</summary>
public sealed class NowPlayingController : IDisposable
{
    private readonly INowPlayingView _view;
    private readonly ISettingsRepository _settings;
    private readonly IGameRepository _games;
    private readonly Func<string, string> _coverPath;
    private readonly TimeProvider _clock;
    private readonly Action<Exception> _logError;
    private readonly NowPlayingSession _session = new();
    private bool _compact, _drawerOpen, _disposed;
    private Game? _shown;

    public NowPlayingController(INowPlayingView view, ISettingsRepository settings, IGameRepository games,
        Func<string, string> coverPath, TimeProvider clock, Action<Exception> logError)
    {
        (_view, _settings, _games, _coverPath, _clock, _logError) = (view, settings, games, coverPath, clock, logError);
        _compact = settings.Get().NowPlayingCompact;
        view.ModeToggleRequested += ToggleMode;
        view.ClockTick += Tick;
    }

    public void Observe(IReadOnlyList<Game> running, DateTimeOffset now)
    {
        if (_disposed) return;
        try
        {
            // A queued snapshot may predate a privacy change in the drawer.
            var current = running.Select(game => _games.Get(game.Id)).OfType<Game>().ToList();
            _session.Observe(current, now);
        }
        catch (Exception ex)
        {
            _session.Observe([], now);
            _logError(ex);
        }
        Render();
    }

    public void RefreshLibrary()
    {
        if (_disposed) return;
        try
        {
            _session.Refresh(_games.Get);
        }
        catch (Exception ex)
        {
            _session.Observe([], _clock.GetUtcNow());
            _logError(ex);
        }
        Render();
    }

    public void SetDrawerOpen(bool open)
    {
        _drawerOpen = open;
        Render();
    }

    public void ApplySettings()
    {
        _compact = _settings.Get().NowPlayingCompact;
        Render(force: true);
    }

    private void ToggleMode()
    {
        if (_shown is null) return;
        try
        {
            _settings.Save(_settings.Get() with { NowPlayingCompact = !_compact });
            _compact = !_compact;
        }
        catch (Exception ex)
        {
            _logError(ex);
            return;
        }
        Render(force: true);
    }

    private void Render(bool force = false)
    {
        var state = _drawerOpen ? null : _session.Current(_clock.GetUtcNow());
        var game = state?.Game;
        if (force || game != _shown)
        {
            _shown = game;
            _view.ShowNowPlaying(game, game?.CoverFile is { } file ? _coverPath(file) : null, _compact);
        }
        if (state is not null) _view.ShowElapsed(state.Elapsed);
    }

    private void Tick()
    {
        if (_shown is not null && _session.Current(_clock.GetUtcNow()) is { } state)
            _view.ShowElapsed(state.Elapsed);
    }

    public void Dispose()
    {
        _disposed = true;
        _view.ModeToggleRequested -= ToggleMode;
        _view.ClockTick -= Tick;
    }
}
