namespace Ludus.Domain;

public record GameTime(Game Game, long Seconds);

/// <summary>What was played in the seven days from one.</summary>
/// <param name="Days">Seconds of each day. A session belongs to the day it began, also after midnight.</param>
/// <param name="Games">The most played first.</param>
public record PlayWeek(DateTime Start, IReadOnlyList<long> Days, IReadOnlyList<GameTime> Games)
{
    private const int Length = 7;

    public DateTime End => Start.AddDays(Length);
    public long Seconds => Days.Sum();

    public static DateTime StartOf(DateTime day, DayOfWeek first) => day.Date.AddDays(-((day.DayOfWeek - first + Length) % Length));

    /// <param name="games">The ones that may be shown: the time of the rest is left out.</param>
    public static PlayWeek Of(DateTime start, IEnumerable<PlaySession> sessions, IEnumerable<Game> games)
    {
        var known = games.ToDictionary(g => g.Id);
        var own = sessions.Where(s => s.StartedAt >= start && s.StartedAt < start.AddDays(Length) && known.ContainsKey(s.GameId)).ToList();
        return new PlayWeek(
            start,
            [.. Enumerable.Range(0, Length).Select(i => own.Where(s => (s.StartedAt.Date - start).Days == i).Sum(s => s.Seconds))],
            [.. own.GroupBy(s => s.GameId).Select(g => new GameTime(known[g.Key], g.Sum(s => s.Seconds))).OrderByDescending(g => g.Seconds).ThenBy(g => g.Game.Name)]);
    }
}
