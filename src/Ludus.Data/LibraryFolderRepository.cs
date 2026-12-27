using Ludus.Domain;
using Microsoft.Data.Sqlite;

namespace Ludus.Data;

public class LibraryFolderRepository(Database database) : ILibraryFolderRepository
{
    private const string Select = "SELECT id, platform_id, path, is_enabled, is_detected FROM library_folders";

    public IReadOnlyList<LibraryFolder> List() => database.Query($"{Select} ORDER BY id", Map);

    public LibraryFolder? Get(long id) => database.Query($"{Select} WHERE id = $id", Map, ("$id", id)).SingleOrDefault();

    public long Add(LibraryFolder folder) =>
        database.Query(
            """
            INSERT INTO library_folders (platform_id, path, is_enabled, is_detected)
            VALUES ($platformId, $path, $isEnabled, $isDetected) RETURNING id
            """,
            r => r.GetInt64(0),
            Parameters(folder)).Single();

    public void Update(LibraryFolder folder) =>
        database.Execute(
            """
            UPDATE library_folders
            SET platform_id = $platformId, path = $path, is_enabled = $isEnabled, is_detected = $isDetected
            WHERE id = $id
            """,
            [("$id", folder.Id), .. Parameters(folder)]);

    public void Delete(long id) => database.Execute("DELETE FROM library_folders WHERE id = $id", ("$id", id));

    private static (string, object?)[] Parameters(LibraryFolder f) =>
        [("$platformId", f.PlatformId), ("$path", f.Path), ("$isEnabled", f.IsEnabled), ("$isDetected", f.IsDetected)];

    private static LibraryFolder Map(SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetBoolean(3), r.GetBoolean(4));
}
