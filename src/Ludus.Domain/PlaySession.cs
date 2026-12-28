namespace Ludus.Domain;

/// <summary>One time that a game was played, in local time.</summary>
/// <param name="Seconds">Less than from start to end when the computer slept.</param>
public record PlaySession(long Id, long GameId, DateTime StartedAt, DateTime EndedAt, long Seconds);

public interface IPlaySessionRepository
{
    /// <summary>The latest first.</summary>
    IReadOnlyList<PlaySession> List();

    /// <summary>The ones that began from one moment until before the other.</summary>
    IReadOnlyList<PlaySession> Between(DateTime from, DateTime to);
    PlaySession? Get(long id);
    long Add(PlaySession session);
    void Update(PlaySession session);

    /// <summary>
    /// Adds time to the one in progress, so that what the user corrected meanwhile stays. Nothing happens if it was deleted
    /// or given to another game.
    /// </summary>
    void Extend(long id, long gameId, DateTime endedAt, long seconds);
    void Delete(long id);
}
