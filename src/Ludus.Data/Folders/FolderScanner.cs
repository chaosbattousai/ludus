using Ludus.Data.Ea;
using Ludus.Data.Ubisoft;
using Ludus.Data.Xbox;
using Ludus.Domain;

namespace Ludus.Data.Folders;

/// <summary>Finds the games copied to plain folders: each subfolder is one. Only reads.</summary>
public class FolderScanner(IExcludedProgramRepository excluded, TimeProvider clock) : IGameScanner
{
    // A game that is still being copied may not have its real program yet, so one search has to come this long after.
    private static readonly TimeSpan CopyingTime = TimeSpan.FromHours(24);

    private static readonly EnumerationOptions Visible = new() { AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };

    private static readonly EnumerationOptions Everywhere = new()
    {
        RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint
    };

    private static readonly string[] StoreFiles = [XboxScanner.Manifest, EaScanner.Manifest, UbisoftScanner.Manifest];

    public string PlatformCode => Platforms.None;

    public ScanOutput Scan(IReadOnlyList<LibraryFolder> known, IReadOnlyList<Game> games)
    {
        var texts = excluded.List().Select(e => e.Text).ToList();
        var byId = games.Where(g => g.ExternalId is not null).ToDictionary(g => g.ExternalId!);
        return new ScanOutput([], known.Where(f => f.IsEnabled).Select(f => ReadFolder(f.Path, byId, texts)).ToList());
    }

    private ScannedLibrary ReadFolder(string path, Dictionary<string, Game> known, IReadOnlyList<string> texts)
    {
        try
        {
            var games = Directory.GetDirectories(path, "*", Visible)
                .Order(StringComparer.OrdinalIgnoreCase)
                .Select(folder => ReadGame(folder, known, texts))
                .OfType<ScannedGame>()
                .ToList();
            // A drive that went away in between would look like a folder whose games were deleted.
            if (Directory.Exists(path)) return new ScannedLibrary(path, true, games);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }

        return new ScannedLibrary(path, false, []);
    }

    /// <returns>Null when there is no program that could be a game.</returns>
    private ScannedGame? ReadGame(string folder, Dictionary<string, Game> known, IReadOnlyList<string> texts)
    {
        // The store that owns it lists its games one by one.
        if (EditRules.PlatformOf(folder, Directory.Exists) != Platforms.None || HoldsGamesOfStore(folder)) return null;

        var name = Path.GetFileName(folder);
        // The name and not the path, so that a game moved to another drive is still the same one.
        var id = name.ToLowerInvariant();
        var game = known.GetValueOrDefault(id);
        var kept = new ScannedGame(id, name, null, null);
        if (game is not null && KeepsProgram(game, folder, texts)) return kept;

        try
        {
            if (Search(folder, texts) is not { } program) return null;
            return game is { IsTargetCustom: true } ? kept : new ScannedGame(id, name, program, null, clock.GetUtcNow().UtcDateTime);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nothing is known about it now, so what was known stays.
            return game is { IsInstalled: true } ? kept : null;
        }
    }

    /// <summary>A copied game may still have the file of its store, also one folder below; a store has several games.</summary>
    private static bool HoldsGamesOfStore(string folder) =>
        Directory.EnumerateDirectories(folder, "*", new EnumerationOptions { IgnoreInaccessible = true })
            .Where(game => StoreFiles.Any(file => File.Exists(Path.Combine(game, file))))
            .Skip(1)
            .Any();

    /// <summary>Searching a folder takes up to seconds, so it is only done when the known program may be wrong.</summary>
    private static bool KeepsProgram(Game game, string folder, IReadOnlyList<string> texts) =>
        game.IsTargetCustom
            ? !Path.IsPathFullyQualified(game.LaunchTarget) || File.Exists(game.LaunchTarget)
            : game.IsInstalled &&
              FolderPath.Contains(folder, game.LaunchTarget) &&
              !ProgramChooser.IsExcluded(game.LaunchTarget, texts) &&
              File.Exists(game.LaunchTarget) &&
              game.ProgramSearchedAt - Directory.GetCreationTimeUtc(folder) >= CopyingTime;

    private static string? Search(string folder, IReadOnlyList<string> texts)
    {
        // The search skips what it cannot open, and this one must not look empty.
        using (var entries = Directory.EnumerateFileSystemEntries(folder).GetEnumerator()) entries.MoveNext();

        var programs = new DirectoryInfo(folder).EnumerateFiles("*.exe", Everywhere)
            .Select(f => new ProgramFile(Path.GetRelativePath(folder, f.FullName), f.Length));
        return ProgramChooser.Choose(programs, texts) is { } program ? Path.Combine(folder, program) : null;
    }
}
