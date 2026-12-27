using Ludus.Domain;
using Microsoft.Data.Sqlite;

namespace Ludus.Data;

public class ExcludedProgramRepository(Database database) : IExcludedProgramRepository
{
    private const string Select = "SELECT id, text FROM excluded_programs";

    public IReadOnlyList<ExcludedProgram> List() => database.Query($"{Select} ORDER BY text", Map);

    public ExcludedProgram? Get(long id) => database.Query($"{Select} WHERE id = $id", Map, ("$id", id)).SingleOrDefault();

    public long Add(ExcludedProgram excluded) =>
        database.Query("INSERT INTO excluded_programs (text) VALUES ($text) RETURNING id", r => r.GetInt64(0), ("$text", excluded.Text)).Single();

    public void Update(ExcludedProgram excluded) =>
        database.Execute("UPDATE excluded_programs SET text = $text WHERE id = $id", ("$id", excluded.Id), ("$text", excluded.Text));

    public void Delete(long id) => database.Execute("DELETE FROM excluded_programs WHERE id = $id", ("$id", id));

    private static ExcludedProgram Map(SqliteDataReader r) => new(r.GetInt64(0), r.GetString(1));
}
