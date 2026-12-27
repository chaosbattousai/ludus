using Ludus.Domain;

namespace Ludus.Data;

public class PinRepository(Database database) : IPinRepository
{
    public PinState? Get() =>
        database.Query(
            "SELECT hash, salt, iterations, failed_attempts, locked_until FROM nsfw_lock",
            r => new PinState(
                r.GetFieldValue<byte[]>(0), r.GetFieldValue<byte[]>(1), r.GetInt32(2), r.GetInt32(3), Database.ToDateTime(r, 4)))
            .SingleOrDefault();

    public void Save(PinState state) =>
        database.Execute(
            """
            INSERT OR REPLACE INTO nsfw_lock (id, hash, salt, iterations, failed_attempts, locked_until)
            VALUES (1, $hash, $salt, $iterations, $failedAttempts, $lockedUntil)
            """,
            ("$hash", state.Hash),
            ("$salt", state.Salt),
            ("$iterations", state.Iterations),
            ("$failedAttempts", state.FailedAttempts),
            ("$lockedUntil", Database.ToText(state.LockedUntil)));

    public void Delete() => database.Execute("DELETE FROM nsfw_lock");
}
