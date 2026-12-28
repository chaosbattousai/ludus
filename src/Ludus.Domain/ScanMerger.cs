namespace Ludus.Domain;

/// <summary>Turns what a scan found into changes, without losing anything the user decided.</summary>
public static class ScanMerger
{
    /// <param name="folders">The known folders, with the ones this scan detected already included.</param>
    /// <returns>New games, with id 0, and only the known games that really change.</returns>
    public static (IReadOnlyList<Game> Added, IReadOnlyList<Game> Updated) Merge(
        IReadOnlyList<Game> current, IReadOnlyList<LibraryFolder> folders, ScanOutput scan, long platformId)
    {
        var found = new Dictionary<string, (ScannedGame Game, long? FolderId, string Library)>();
        var readFolders = new HashSet<long>();
        foreach (var library in scan.Libraries.Where(l => l.WasRead))
        {
            var folderId = folders.FirstOrDefault(f => f.PlatformId == platformId && FolderPath.AreSame(f.Path, library.Path))?.Id;
            if (folderId is { } id) readFolders.Add(id);
            foreach (var game in library.Games) found.TryAdd(game.ExternalId, (game, folderId, library.Path));
        }

        var known = current.Where(g => g.IsDetected && g.PlatformId == platformId && g.ExternalId is not null).ToList();
        var knownIds = known.Select(g => g.ExternalId!).ToHashSet();
        var byHand = current.Where(g => !g.IsDetected).Select(g => g.LaunchTarget).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = found.Values
            .Where(f => !knownIds.Contains(f.Game.ExternalId) && f.Game.LaunchTarget is { } target && !byHand.Contains(target) &&
                !IsByHand(f.Library, f.Game))
            .Select(f => new Game(0, platformId, f.FolderId, f.Game.ExternalId, f.Game.Name, false, f.Game.LaunchTarget!, null, null,
                false, null, f.Game.LastPlayed, true, false, IsNsfw(f.Library, f.Game), IsNsfw(f.Library, f.Game), true, false, f.Game.ProgramSearchedAt)
            {
                FolderName = f.Game.FolderName, PlaySeconds = f.Game.PlaySeconds ?? 0
            })
            .ToList();
        var updated = known
            .Select(g => (Before: g, After: Refresh(g)))
            .Where(p => p.Before != p.After)
            .Select(p => p.After)
            .ToList();
        return (added, updated);

        // The same game under another row that the user marked: its name must not show either.
        bool IsNsfw(string library, ScannedGame game) => current.Any(g => g.IsNsfw && IsInside(library, game, g));

        // A store that names the folder of the game opens it in its own way, so the targets never match.
        bool IsByHand(string library, ScannedGame game) =>
            game.FolderName is not null && current.Any(g => !g.IsDetected && IsInside(library, game, g));

        static bool IsInside(string library, ScannedGame game, Game other)
        {
            var path = game.LaunchTarget?.StartsWith("steam://rungameid/", StringComparison.OrdinalIgnoreCase) == true
                ? GameFolders.SteamGamePath(library, game.FolderName)
                : Path.Combine(library, game.FolderName ?? game.Name);
            return path is not null && FolderPath.Contains(path, other.LaunchTarget);
        }

        Game Refresh(Game game)
        {
            if (found.TryGetValue(game.ExternalId!, out var match))
            {
                return game with
                {
                    Name = game.IsNameCustom ? game.Name : match.Game.Name,
                    LaunchTarget = game.IsTargetCustom ? game.LaunchTarget : match.Game.LaunchTarget ?? game.LaunchTarget,
                    ProgramSearchedAt = match.Game.ProgramSearchedAt ?? game.ProgramSearchedAt,
                    LibraryFolderId = match.FolderId,
                    FolderName = match.Game.FolderName,
                    PlaySeconds = match.Game.PlaySeconds ?? game.PlaySeconds,
                    LastPlayed = Newer(game.LastPlayed, match.Game.LastPlayed),
                    IsInstalled = true
                };
            }

            // Gone only when the place where it was could be looked at, or that place no longer exists for the store.
            var isGone = game.LibraryFolderId is { } folder ? readFolders.Contains(folder) : scan.DetectedFolders is not null;
            return isGone ? game with { IsInstalled = false } : game;
        }
    }

    private static DateTime? Newer(DateTime? a, DateTime? b) => a is null || b > a ? b : a;
}
