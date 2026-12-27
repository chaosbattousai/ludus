using Ludus.Domain;
using Microsoft.Data.Sqlite;

namespace Ludus.Data;

public class GameRepository(Database database) : IGameRepository
{
    private const string Select =
        """
        SELECT id, platform_id, library_folder_id, external_id, name, is_name_custom, launch_target, launch_arguments,
               cover_file, is_cover_custom, store_attempted_at, last_played_at, is_installed, is_hidden, is_nsfw,
               is_nsfw_decided, is_detected, is_target_custom, program_searched_at, folder_name, is_favorite, play_seconds
        FROM games
        """;

    // One process owns the database, so this is enough to keep two writers apart.
    private readonly Lock _writing = new();

    public IReadOnlyList<Game> List() => database.Query($"{Select} ORDER BY id", Map);

    public Game? Get(long id) => database.Query($"{Select} WHERE id = $id", Map, ("$id", id)).SingleOrDefault();

    public long Add(Game game) =>
        database.Query(
            """
            INSERT INTO games (
                platform_id, library_folder_id, external_id, name, is_name_custom, launch_target, launch_arguments,
                cover_file, is_cover_custom, store_attempted_at, last_played_at, is_installed, is_hidden, is_nsfw,
                is_nsfw_decided, is_detected, is_target_custom, program_searched_at, folder_name, is_favorite, play_seconds)
            VALUES (
                $platformId, $libraryFolderId, $externalId, $name, $isNameCustom, $launchTarget, $launchArguments,
                $coverFile, $isCoverCustom, $storeAttemptedAt, $lastPlayed, $isInstalled, $isHidden, $isNsfw,
                $isNsfwDecided, $isDetected, $isTargetCustom, $programSearchedAt, $folderName, $isFavorite, $playSeconds)
            RETURNING id
            """,
            r => r.GetInt64(0),
            Parameters(game)).Single();

    public bool Modify(long id, Func<Game, Game> change)
    {
        lock (_writing)
        {
            if (Get(id) is not { } game) return false;
            var changed = change(game);
            if (changed == game) return false;
            Update(changed);
            return true;
        }
    }

    public void Update(Game game)
    {
        lock (_writing) Save(game);
    }

    private void Save(Game game) =>
        database.Execute(
            """
            UPDATE games SET
                platform_id = $platformId,
                library_folder_id = $libraryFolderId,
                external_id = $externalId,
                name = $name,
                is_name_custom = $isNameCustom,
                launch_target = $launchTarget,
                launch_arguments = $launchArguments,
                cover_file = $coverFile,
                is_cover_custom = $isCoverCustom,
                store_attempted_at = $storeAttemptedAt,
                last_played_at = $lastPlayed,
                is_installed = $isInstalled,
                is_hidden = $isHidden,
                is_nsfw = $isNsfw,
                is_nsfw_decided = $isNsfwDecided,
                is_detected = $isDetected,
                is_target_custom = $isTargetCustom,
                program_searched_at = $programSearchedAt,
                folder_name = $folderName,
                is_favorite = $isFavorite,
                play_seconds = $playSeconds
            WHERE id = $id
            """,
            [("$id", game.Id), .. Parameters(game)]);

    public void Delete(long id) => database.Execute("DELETE FROM games WHERE id = $id", ("$id", id));

    private static (string, object?)[] Parameters(Game g) =>
    [
        ("$platformId", g.PlatformId),
        ("$libraryFolderId", g.LibraryFolderId),
        ("$externalId", g.ExternalId),
        ("$name", g.Name),
        ("$isNameCustom", g.IsNameCustom),
        ("$launchTarget", g.LaunchTarget),
        ("$launchArguments", g.LaunchArguments),
        ("$coverFile", g.CoverFile),
        ("$isCoverCustom", g.IsCoverCustom),
        ("$storeAttemptedAt", Database.ToText(g.StoreAttemptedAt)),
        ("$lastPlayed", Database.ToText(g.LastPlayed)),
        ("$isInstalled", g.IsInstalled),
        ("$isHidden", g.IsHidden),
        ("$isNsfw", g.IsNsfw),
        ("$isNsfwDecided", g.IsNsfwDecided),
        ("$isDetected", g.IsDetected),
        ("$isTargetCustom", g.IsTargetCustom),
        ("$programSearchedAt", Database.ToText(g.ProgramSearchedAt)),
        ("$folderName", g.FolderName),
        ("$isFavorite", g.IsFavorite),
        ("$playSeconds", g.PlaySeconds)
    ];

    private static Game Map(SqliteDataReader r) => new(
        r.GetInt64(0),
        r.GetInt64(1),
        r.IsDBNull(2) ? null : r.GetInt64(2),
        Database.ToNullableText(r, 3),
        r.GetString(4),
        r.GetBoolean(5),
        r.GetString(6),
        Database.ToNullableText(r, 7),
        Database.ToNullableText(r, 8),
        r.GetBoolean(9),
        Database.ToDateTime(r, 10),
        Database.ToDateTime(r, 11),
        r.GetBoolean(12),
        r.GetBoolean(13),
        r.GetBoolean(14),
        r.GetBoolean(15),
        r.GetBoolean(16),
        r.GetBoolean(17),
        Database.ToDateTime(r, 18))
    {
        FolderName = Database.ToNullableText(r, 19),
        IsFavorite = r.GetBoolean(20),
        PlaySeconds = r.GetInt64(21)
    };
}
