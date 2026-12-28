namespace Ludus.Domain;

/// <summary>Adds up the time of the games that are running, from one look to the next.</summary>
public class PlayCounter
{
    private static readonly TimeSpan
        SaveEvery = TimeSpan.FromMinutes(1),
        // After a longer one the computer was asleep, or its clock was changed.
        LongestGap = TimeSpan.FromSeconds(45);

    private readonly Dictionary<long, TimeSpan> _unsaved = [];
    private IReadOnlySet<long> _running = new HashSet<long>();
    private DateTimeOffset? _lookedAt;
    private TimeSpan _sinceSave;

    internal static TimeSpan Gap(DateTimeOffset? last, DateTimeOffset now)
    {
        var gap = now - last ?? TimeSpan.Zero;
        return gap < TimeSpan.Zero || gap > LongestGap ? TimeSpan.Zero : gap;
    }

    /// <returns>The seconds to save now, by game.</returns>
    public IReadOnlyDictionary<long, long> Look(IReadOnlySet<long> running, DateTimeOffset now)
    {
        var gap = Gap(_lookedAt, now);
        foreach (var id in running.Where(_running.Contains)) _unsaved[id] = _unsaved.GetValueOrDefault(id) + gap;
        (_running, _lookedAt) = (running, now);

        _sinceSave += gap;
        var isTime = _sinceSave >= SaveEvery;
        if (isTime) _sinceSave = TimeSpan.Zero;
        return Take(id => isTime || !running.Contains(id));
    }

    /// <returns>What was not saved yet, by game.</returns>
    public IReadOnlyDictionary<long, long> Flush() => Take(_ => true);

    /// <summary>For what could not be saved: it goes with the next ones.</summary>
    public void PutBack(long id, long seconds) => _unsaved[id] = _unsaved.GetValueOrDefault(id) + TimeSpan.FromSeconds(seconds);

    private Dictionary<long, long> Take(Func<long, bool> isWanted)
    {
        var taken = new Dictionary<long, long>();
        foreach (var id in _unsaved.Keys.Where(isWanted).ToList())
        {
            var seconds = (long)_unsaved[id].TotalSeconds;
            if (seconds > 0) taken[id] = seconds;
            // What is left of a second goes on with the game.
            if (_running.Contains(id)) _unsaved[id] -= TimeSpan.FromSeconds(seconds);
            else _unsaved.Remove(id);
        }

        return taken;
    }
}
