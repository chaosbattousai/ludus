using Ludus.Domain;

namespace Ludus.Data;

public class MeterRepository(Database database) : IMeterRepository
{
    public IReadOnlyList<Meter> List() =>
        database.Query(
            "SELECT id, code, is_enabled, position FROM meters ORDER BY position, id",
            r => new Meter(r.GetInt64(0), r.GetString(1), r.GetBoolean(2), r.GetInt32(3)));

    public void Update(Meter meter) =>
        database.Execute(
            "UPDATE meters SET is_enabled = $isEnabled, position = $position WHERE id = $id",
            ("$id", meter.Id),
            ("$isEnabled", meter.IsEnabled),
            ("$position", meter.Position));
}
