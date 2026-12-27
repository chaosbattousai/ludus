using Ludus.Domain;
using Microsoft.Data.Sqlite;

namespace Ludus.Data;

public class PlatformRepository(Database database) : IPlatformRepository
{
    private const string Select = "SELECT id, code, name, is_enabled, is_built_in FROM platforms";

    public IReadOnlyList<Platform> List() => database.Query($"{Select} ORDER BY id", Map);

    public Platform? Get(long id) => database.Query($"{Select} WHERE id = $id", Map, ("$id", id)).SingleOrDefault();

    public long Add(Platform platform) =>
        database.Query(
            """
            INSERT INTO platforms (code, name, is_enabled, is_built_in)
            VALUES ($code, $name, $isEnabled, $isBuiltIn) RETURNING id
            """,
            r => r.GetInt64(0),
            Parameters(platform)).Single();

    public void Update(Platform platform) =>
        database.Execute(
            "UPDATE platforms SET code = $code, name = $name, is_enabled = $isEnabled, is_built_in = $isBuiltIn WHERE id = $id",
            [("$id", platform.Id), .. Parameters(platform)]);

    public void Delete(long id) => database.Execute("DELETE FROM platforms WHERE id = $id", ("$id", id));

    private static (string, object?)[] Parameters(Platform p) =>
        [("$code", p.Code), ("$name", p.Name), ("$isEnabled", p.IsEnabled), ("$isBuiltIn", p.IsBuiltIn)];

    private static Platform Map(SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetBoolean(3), r.GetBoolean(4));
}
