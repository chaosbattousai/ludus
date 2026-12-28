using Ludus.Domain;

namespace Ludus.App.Controllers;

public interface IRunningPrograms
{
    /// <summary>The path of each one, for the ones that Windows tells.</summary>
    IReadOnlyList<string> List();
}

/// <summary>
/// Records when each game is played, whoever started it, and counts the time of the ones whose store does not say it.
/// </summary>
/// <param name="clock">For the time played: it may stop while the computer sleeps.</param>
/// <param name="systemClock">For the date of the last session.</param>
public class PlayTimeController(
    IGameRepository games, ILibraryFolderRepository folders, IPlatformRepository platforms, IRunningPrograms programs, TimeProvider clock,
    Action<Exception> logError, IExcludedProgramRepository exclusions, TimeProvider systemClock,
    IPlaySessionRepository sessions)
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);

    // The looks come from a thread and the end from another.
    private readonly Lock _gate = new();
    private readonly PlayCounter _counter = new();
    private readonly SessionRecorder _recorder = new();
    // The time may be saved long after the game ended.
    private readonly Dictionary<long, DateTime> _seenAt = [];
    private bool _isStopped;
    private bool _hasFailed;

    /// <summary>Raised after a successful observation, including when no game was found.</summary>
    public event Action<IReadOnlyList<Game>, DateTimeOffset>? GamesObserved;

    /// <returns>False when there is nothing left to do.</returns>
    public bool Look()
    {
        IReadOnlyList<Game>? observed = null;
        DateTimeOffset now = default;
        lock (_gate)
        {
            if (_isStopped) return false;
            try
            {
                var known = folders.List();
                var stores = platforms.List();
                var installed = games.List().Where(g => g.IsInstalled).ToList();
                var running = programs.List();
                now = clock.GetUtcNow();

                // Disabled libraries still help disambiguate manual shortcuts to the same game.
                var sessionPlaces = installed.SelectMany(g => GameFolders.ForSession(g, known, stores, includeDisabled: true)
                    .Select(folder => (g, folder))).ToList();
                var excluded = exclusions.List().Select(e => e.Text).ToList();
                var session = GameFolders.RunningForSession(sessionPlaces, running.Where(p => !ProgramChooser.IsExcluded(p, excluded)));
                observed = installed.Where(g => session.Contains(g.Id) &&
                    stores.Any(s => s.Id == g.PlatformId && s.IsEnabled) &&
                    !known.Any(f => f.Id == g.LibraryFolderId && !f.IsEnabled)).ToList();

                var places = installed.SelectMany(g => GameFolders.Of(g, known, stores).Select(folder => (g, folder))).ToList();
                var counted = GameFolders.Running(places, running);
                var local = systemClock.GetLocalNow().DateTime;
                foreach (var id in counted) _seenAt[id] = local;
                // Only the games that are certain: the ones that share a program would write the same time several times.
                // A hidden one is often not a game, but a program of the store that is always open.
                var played = installed.Where(g => !g.IsHidden && session.Contains(g.Id)).Select(g => g.Id).ToHashSet();
                Save(_counter.Look(counted, now), _recorder.Look(played, now, local));
                _hasFailed = false;
            }
            catch (Exception ex)
            {
                // Once, and not at each look.
                if (!_hasFailed) logError(ex);
                _hasFailed = true;
            }
        }

        if (observed is not null) GamesObserved?.Invoke(observed, now);
        return true;
    }

    /// <summary>Saves what is left.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            _isStopped = true;
            try
            {
                Save(_counter.Flush(), _recorder.Finish());
            }
            catch (Exception ex)
            {
                logError(ex);
            }
        }
    }

    private void Save(IReadOnlyDictionary<long, long> seconds, IReadOnlyList<PlaySession> played)
    {
        List<Exception> failures = [];
        foreach (var (id, more) in seconds)
        {
            try
            {
                var seen = _seenAt[id];
                games.Modify(id, g => g with
                {
                    PlaySeconds = g.PlaySeconds + more,
                    LastPlayed = g.LastPlayed > seen ? g.LastPlayed : seen
                });
            }
            catch (Exception ex)
            {
                _counter.PutBack(id, more);
                failures.Add(ex);
            }
        }

        foreach (var session in played)
        {
            try
            {
                Save(session);
            }
            catch (Exception ex)
            {
                // The recorder gives it again in the next look.
                failures.Add(ex);
            }
        }

        if (failures.Count > 0) throw new AggregateException(failures);
    }

    private void Save(PlaySession session)
    {
        if (games.Get(session.GameId) is null)
        {
            _recorder.Forget(session);
            return;
        }

        var id = session.Id;
        if (id == 0) id = sessions.Add(session);
        else sessions.Extend(id, session.GameId, session.EndedAt, session.Seconds);
        _recorder.Saved(session, id);
    }
}
