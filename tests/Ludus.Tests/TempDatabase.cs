using Ludus.Data;
using Microsoft.Data.Sqlite;

namespace Ludus.Tests;

/// <summary>A migrated database in its own temporary folder.</summary>
public sealed class TempDatabase : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "Ludus.Tests", Guid.NewGuid().ToString("N"));

    public TempDatabase()
    {
        Database = new Database(Path.Combine(_folder, "drawer.db"));
        Database.Migrate();
    }

    public Database Database { get; }

    public void Dispose()
    {
        // Pooled connections keep the file open.
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }
}
