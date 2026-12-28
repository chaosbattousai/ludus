using Ludus.Domain;

namespace Ludus.App.Controllers;

public interface INowPlayingView
{
    event Action? ModeToggleRequested;
    event Action? ClockTick;
    void ShowNowPlaying(Game? game, string? coverPath, bool compact);
    void ShowElapsed(TimeSpan elapsed);

    /// <summary>After the other two: the game ended, and this is what it was played this week.</summary>
    void ShowSummary(long weekSeconds);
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
    private readonly Func<Game, long> _weekSeconds;
    private Game? _shown;
    private bool _shownEnded;
    private Summary? _summary;

    private sealed record Summary(NowPlayingState State, long WeekSeconds, DateTimeOffset Until);

    public NowPlayingController(INowPlayingView view, ISettingsRepository settings, IGameRepository games,
        Func<string, string> coverPath, TimeProvider clock, Action<Exception> logError, Func<Game, long> weekSeconds)
    {
        (_view, _settings, _games, _coverPath, _clock, _logError, _weekSeconds) =
            (view, settings, games, coverPath, clock, logError, weekSeconds);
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
            var before = _session.Latest;
            _session.Observe(current, now);
            if (_session.Latest is not null) _summary = null;
            else if (before is not null) _summary = Summarize(before);
        }
        catch (Exception ex)
        {
            _session.Observe([], now);
            _summary = null;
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
            if (_summary is { } summary && Visible(summary.State.Game.Id) is null) _summary = null;
        }
        catch (Exception ex)
        {
            _session.Observe([], _clock.GetUtcNow());
            _summary = null;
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

    private Game? Visible(long id) => _games.Get(id) is { } game && NowPlayingSession.CanShow(game) ? game : null;

    /// <returns>Null when there is nothing to tell, or nobody wants it.</returns>
    private Summary? Summarize(NowPlayingState ended)
    {
        var seconds = _settings.Get().SummarySeconds;
        // It may have left the bar because it is private now, and not because it ended.
        if (seconds == 0 || ended.Elapsed < SessionRecorder.Shortest || Visible(ended.Game.Id) is not { } game) return null;
        return new Summary(ended with { Game = game }, _weekSeconds(game), _clock.GetUtcNow().AddSeconds(seconds));
    }

    private void Render(bool force = false)
    {
        var now = _clock.GetUtcNow();
        if (_summary?.Until <= now) _summary = null;
        var state = _drawerOpen ? null : _session.Current(now) ?? _summary?.State;
        var (game, hasEnded) = (state?.Game, state is not null && _summary is not null);
        if (force || game != _shown || hasEnded != _shownEnded)
        {
            (_shown, _shownEnded) = (game, hasEnded);
            _view.ShowNowPlaying(game, game?.CoverFile is { } file ? _coverPath(file) : null, _compact);
        }
        if (state is null) return;
        _view.ShowElapsed(state.Elapsed);
        if (hasEnded) _view.ShowSummary(_summary!.WeekSeconds);
    }

    private void Tick()
    {
        if (_summary?.Until <= _clock.GetUtcNow()) Render();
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
