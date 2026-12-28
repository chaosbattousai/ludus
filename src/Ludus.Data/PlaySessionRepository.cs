using Ludus.Domain;
using Microsoft.Data.Sqlite;

namespace Ludus.Data;

public class PlaySessionRepository(Database database) : IPlaySessionRepository
{
    private const string Select = "SELECT id, game_id, started_at, ended_at, seconds FROM play_sessions";

    public IReadOnlyList<PlaySession> List() => database.Query($"{Select} ORDER BY started_at DESC, id DESC", Map);

    public IReadOnlyList<PlaySession> Between(DateTime from, DateTime to) => database.Query(
        $"{Select} WHERE started_at >= $from AND started_at < $to ORDER BY started_at DESC, id DESC", Map,
        ("$from", Database.ToText(from)), ("$to", Database.ToText(to)));

    public PlaySession? Get(long id) => database.Query($"{Select} WHERE id = $id", Map, ("$id", id)).SingleOrDefault();

    public long Add(PlaySession session) => database.Query(
        """
        INSERT INTO play_sessions (game_id, started_at, ended_at, seconds)
        VALUES ($gameId, $startedAt, $endedAt, $seconds)
        RETURNING id
        """,
        r => r.GetInt64(0),
        Parameters(session)).Single();

    public void Update(PlaySession session) => database.Execute(
        "UPDATE play_sessions SET game_id = $gameId, started_at = $startedAt, ended_at = $endedAt, seconds = $seconds WHERE id = $id",
        [("$id", session.Id), .. Parameters(session)]);

    public void Extend(long id, long gameId, DateTime endedAt, long seconds) => database.Execute(
        "UPDATE play_sessions SET ended_at = max(ended_at, $endedAt), seconds = seconds + $seconds WHERE id = $id AND game_id = $gameId",
        ("$id", id), ("$gameId", gameId), ("$endedAt", Database.ToText(endedAt)), ("$seconds", seconds));

    public void Delete(long id) => database.Execute("DELETE FROM play_sessions WHERE id = $id", ("$id", id));

    private static (string, object?)[] Parameters(PlaySession s) =>
    [
        ("$gameId", s.GameId), ("$startedAt", Database.ToText(s.StartedAt)), ("$endedAt", Database.ToText(s.EndedAt)), ("$seconds", s.Seconds)
    ];

    private static PlaySession Map(SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetInt64(1), Database.ToDateTime(r.GetString(2)), Database.ToDateTime(r.GetString(3)), r.GetInt64(4));
}
