namespace Ludus.Domain;

public sealed record NowPlayingState(Game Game, TimeSpan Elapsed);

/// <summary>Tracks continuous sessions separately from the library totals, including Steam.</summary>
public sealed class NowPlayingSession
{
    private readonly List<NowPlayingState> _active = [];
    private DateTimeOffset? _last;

    public void Observe(IReadOnlyList<Game> running, DateTimeOffset now)
    {
        var gap = PlayCounter.Gap(_last, now);
        _last = now;
        var visible = running.Where(CanShow).ToDictionary(g => g.Id);
        for (var i = _active.Count - 1; i >= 0; i--)
        {
            var state = _active[i];
            if (visible.Remove(state.Game.Id, out var game))
                _active[i] = new(game, state.Elapsed + gap);
            else
                _active.RemoveAt(i);
        }

        // New games come first, with a stable tie break within a single observation.
        foreach (var game in visible.Values.OrderByDescending(g => g.Id))
            _active.Insert(0, new(game, TimeSpan.Zero));
    }

    /// <summary>Apply library edits without treating them as another observation of running programs.</summary>
    public void Refresh(Func<long, Game?> find)
    {
        for (var i = _active.Count - 1; i >= 0; i--)
        {
            var state = _active[i];
            if (find(state.Game.Id) is { } game && CanShow(game))
                _active[i] = state with { Game = game };
            else
                _active.RemoveAt(i);
        }
    }

    public static bool CanShow(Game game) => game.IsInstalled && !game.IsHidden && !game.IsNsfw &&
        (!game.IsDetected || game.IsNsfwDecided);

    /// <summary>As it was in the last observation.</summary>
    public NowPlayingState? Latest => _active.FirstOrDefault();

    public NowPlayingState? Current(DateTimeOffset now) => _active.FirstOrDefault() is { } state
        ? state with { Elapsed = state.Elapsed + PlayCounter.Gap(_last, now) }
        : null;
}
