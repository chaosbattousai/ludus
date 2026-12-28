using Ludus.Domain;

namespace Ludus.App.Controllers;

public record SessionRow(PlaySession Session, string GameName);

/// <summary>A session as the form has it.</summary>
/// <param name="Id">Null for a new one.</param>
/// <param name="Time">The hour it began, as the user wrote it.</param>
/// <param name="WasMinutes">What the form had when it was filled: the one in progress grows meanwhile.</param>
public record SessionDraft(long? Id, long? GameId, DateTime? Day, string Time, int Minutes, int? WasMinutes = null);

/// <summary>Corrects the history. The hours of the games that Ludus counts follow it; the rest are the ones of their store.</summary>
/// <param name="isUnlocked">Whether NSFW games may be named.</param>
public class PlaySessionsController(
    IPlaySessionRepository sessions, IGameRepository games, IPlatformRepository platforms, Func<bool> isUnlocked, TimeProvider clock)
{
    public event Action? Changed;

    public IReadOnlyList<Game> ListGames() => GameFilter.ForSettings(games.List(), isUnlocked());

    public IReadOnlyList<SessionRow> List()
    {
        var names = ListGames().ToDictionary(g => g.Id, g => g.Name);
        return sessions.List().Where(s => names.ContainsKey(s.GameId)).Select(s => new SessionRow(s, names[s.GameId])).ToList();
    }

    /// <returns>The message to show, or null when it went well.</returns>
    public string? Save(SessionDraft draft)
    {
        if (ListGames().FirstOrDefault(g => g.Id == draft.GameId) is not { } game) return Texts.Get("sessions.game_missing");
        var start = SessionRules.ReadStart(draft.Day, draft.Time);
        var before = draft.Id is { } id ? sessions.Get(id) : null;
        // The form has no seconds, and the one in progress may be longer than when it was filled: only other minutes change them.
        var seconds = before is not null && draft.Minutes == draft.WasMinutes ? before.Seconds : draft.Minutes * 60L;
        if (SessionRules.Check(start, (int)(seconds / 60), clock.GetLocalNow().DateTime) is { } wrong) return wrong;

        var session = new PlaySession(before?.Id ?? 0, game.Id, start!.Value, start.Value.AddSeconds(seconds), seconds);
        if (before is null) sessions.Add(session);
        else sessions.Update(session);

        // In one step for the same game: the hours never go below zero, so taking and giving back could add time.
        var isSameGame = before?.GameId == session.GameId;
        if (before is not null) TakeHours(before, isSameGame ? before.Seconds - session.Seconds : before.Seconds);
        AddHours(session.GameId, isSameGame ? 0 : session.Seconds, g => g.LastPlayed > session.EndedAt ? g.LastPlayed : session.EndedAt);
        Changed?.Invoke();
        return null;
    }

    public void Delete(long id)
    {
        if (sessions.Get(id) is not { } session) return;
        sessions.Delete(id);
        TakeHours(session, session.Seconds);
        Changed?.Invoke();
    }

    /// <param name="gone">No longer in the history like this.</param>
    private void TakeHours(PlaySession gone, long seconds)
    {
        var latest = sessions.List().Where(s => s.GameId == gone.GameId).Max(s => (DateTime?)s.EndedAt);
        // Without another one, what was known is better than nothing.
        AddHours(gone.GameId, -seconds, g => g.LastPlayed == gone.EndedAt ? latest ?? g.LastPlayed : g.LastPlayed);
    }

    private void AddHours(long gameId, long seconds, Func<Game, DateTime?> lastPlayed)
    {
        var known = platforms.List();
        games.Modify(gameId, g => GameFolders.IsTimedByStore(g, known) ? g : g with
        {
            PlaySeconds = Math.Max(0, g.PlaySeconds + seconds),
            LastPlayed = lastPlayed(g)
        });
    }
}
