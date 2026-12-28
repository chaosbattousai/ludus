namespace Ludus.Domain;

/// <summary>Tells when each game was played, from one look to the next.</summary>
public class SessionRecorder
{
    /// <summary>Less is a game that did not start. Also what is lost, at most, if the computer goes off.</summary>
    public static readonly TimeSpan Shortest = TimeSpan.FromMinutes(1);

    private sealed class Track(long gameId, DateTime startedAt)
    {
        public long Id;
        public DateTime EndedAt;
        public TimeSpan Unsaved;
        public bool IsOver;

        public long GameId => gameId;
        public DateTime StartedAt { get; } = startedAt;
        public PlaySession ToSession() => new(Id, gameId, StartedAt, EndedAt, (long)Unsaved.TotalSeconds);
    }

    private readonly List<Track> _tracks = [];
    private DateTimeOffset? _lookedAt;

    /// <param name="now">For lengths: it may stop while the computer sleeps.</param>
    /// <param name="local">For dates.</param>
    /// <returns>
    /// What to save now. Without id it is a new session; with it, the seconds are the ones to add. They come again
    /// until <see cref="Saved"/> is called.
    /// </returns>
    public IReadOnlyList<PlaySession> Look(IReadOnlySet<long> running, DateTimeOffset now, DateTime local)
    {
        var gap = PlayCounter.Gap(_lookedAt, now);
        _lookedAt = now;
        foreach (var track in _tracks.Where(t => !t.IsOver))
        {
            if (running.Contains(track.GameId)) (track.Unsaved, track.EndedAt) = (track.Unsaved + gap, local);
            else track.IsOver = true;
        }

        _tracks.AddRange(running.Where(id => !_tracks.Any(t => t.GameId == id && !t.IsOver)).Select(id => new Track(id, local) { EndedAt = local }).ToList());
        return Due();
    }

    /// <returns>What is left, when there will be no more looks.</returns>
    public IReadOnlyList<PlaySession> Finish()
    {
        foreach (var track in _tracks) track.IsOver = true;
        return Due();
    }

    public void Saved(PlaySession session, long id)
    {
        if (Find(session) is not { } track) return;
        track.Id = id;
        track.Unsaved -= TimeSpan.FromSeconds(session.Seconds);
        if (track.IsOver) _tracks.Remove(track);
    }

    /// <summary>For the one of a game that is gone.</summary>
    public void Forget(PlaySession session)
    {
        if (Find(session) is { } track) _tracks.Remove(track);
    }

    private Track? Find(PlaySession session) => _tracks.FirstOrDefault(t => t.GameId == session.GameId && t.StartedAt == session.StartedAt);

    private List<PlaySession> Due()
    {
        _tracks.RemoveAll(t => t.IsOver && t.Unsaved < (t.Id == 0 ? Shortest : TimeSpan.FromSeconds(1)));
        return _tracks.Where(t => t.IsOver || t.Unsaved >= Shortest).Select(t => t.ToSession()).ToList();
    }
}
