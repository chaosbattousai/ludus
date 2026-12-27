namespace Ludus.Domain;

/// <summary>Brings the database up to date with what the stores have installed.</summary>
public class LibraryService(
    IEnumerable<IGameScanner> scanners, IPlatformRepository platforms, ILibraryFolderRepository folders, IGameRepository games,
    ISettingsRepository settings)
{
    // Two overlapping scans would both see a game as new and add it twice.
    private readonly Lock _gate = new();

    /// <returns>True when something changed.</returns>
    public bool Refresh()
    {
        lock (_gate)
        {
            var changed = false;
            foreach (var scanner in scanners)
            {
                var platform = platforms.List().FirstOrDefault(p => p.Code == scanner.PlatformCode);
                if (platform is not { IsEnabled: true }) continue;

                var scan = scanner.Scan(
                    folders.List().Where(f => f.PlatformId == platform.Id).ToList(),
                    games.List().Where(g => g.IsDetected && g.PlatformId == platform.Id).ToList());
                scan = WithoutFoldersOfOthers(platform, scan);
                changed |= SyncFolders(platform.Id, scan.DetectedFolders);
                changed |= SyncGames(platform.Id, scan);
            }

            return changed | SettleMarks();
        }
    }

    /// <summary>With the marking off nobody will ask the store, and a game that waits for its answer is not listed.</summary>
    private bool SettleMarks()
    {
        if (settings.Get().MarkAdult) return false;

        var changed = false;
        foreach (var game in games.List().Where(g => !g.IsNsfwDecided))
        {
            changed |= games.Modify(game.Id, current => current with { IsNsfwDecided = true });
        }

        return changed;
    }

    /// <summary>
    /// A folder has a single row. One that the user added by hand stays plain when a store uses it too: the games of the
    /// store are found there by their program, and the others would leave the drawer. Steam is apart, because its games
    /// are not in that folder but deeper. One of another store stays with it, and the games of both are listed.
    /// </summary>
    private ScanOutput WithoutFoldersOfOthers(Platform platform, ScanOutput scan)
    {
        var plain = platforms.List().FirstOrDefault(p => p.Code == Platforms.None)?.Id;
        var others = folders.List().Where(f => f.PlatformId != platform.Id).ToList();
        return new ScanOutput(
            scan.DetectedFolders?.Where(path => OwnerOf(path) is not { } owner || (owner == plain && platform.Code == Platforms.Steam)).ToList(),
            scan.Libraries.Where(library => OwnerOf(library.Path) is not { } owner || owner != plain || platform.Code == Platforms.Steam).ToList());

        long? OwnerOf(string path) => others.FirstOrDefault(f => FolderPath.AreSame(f.Path, path))?.PlatformId;
    }

    private bool SyncFolders(long platformId, IReadOnlyList<string>? detected)
    {
        if (detected is null) return false;

        var changed = false;
        // Listed after the scan, so what the user changed meanwhile is not undone.
        var all = folders.List();
        var known = all.Where(f => f.PlatformId == platformId).ToList();
        foreach (var path in detected.Select(FolderPath.Normalize).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var folder = known.FirstOrDefault(f => FolderPath.AreSame(f.Path, path));
            if (folder is { IsDetected: true }) continue;

            if (folder is null)
            {
                // It was a plain folder until the store began to use it, and a path is only kept once.
                if (all.FirstOrDefault(f => FolderPath.AreSame(f.Path, path)) is { } plain) folders.Delete(plain.Id);
                folders.Add(new LibraryFolder(0, platformId, path, true, true));
            }
            else
            {
                folders.Update(folder with { IsDetected = true });
            }

            changed = true;
        }

        foreach (var folder in known.Where(f => f.IsDetected && !detected.Any(path => FolderPath.AreSame(path, f.Path))))
        {
            folders.Delete(folder.Id);
            changed = true;
        }

        return changed;
    }

    private bool SyncGames(long platformId, ScanOutput scan)
    {
        var known = games.List();
        var before = known.ToDictionary(g => g.Id);
        var (added, updated) = ScanMerger.Merge(known, folders.List(), scan, platformId);
        foreach (var game in added) games.Add(game);

        var changed = added.Count > 0;
        foreach (var scanned in updated)
        {
            // Takes only what a scan knows: the rest belongs to the user, who may be editing it now.
            changed |= games.Modify(scanned.Id, current => current with
            {
                LibraryFolderId = scanned.LibraryFolderId,
                FolderName = scanned.FolderName,
                Name = current.IsNameCustom ? current.Name : scanned.Name,
                // Only what this scan found out: the user may have emptied the program to have it searched again.
                LaunchTarget = current.IsTargetCustom || scanned.LaunchTarget == before[scanned.Id].LaunchTarget ? current.LaunchTarget : scanned.LaunchTarget,
                ProgramSearchedAt = scanned.ProgramSearchedAt,
                // The time counted since this scan began stays, unless the store says another one.
                PlaySeconds = scanned.PlaySeconds == before[scanned.Id].PlaySeconds ? current.PlaySeconds : scanned.PlaySeconds,
                LastPlayed = current.LastPlayed > scanned.LastPlayed ? current.LastPlayed : scanned.LastPlayed ?? current.LastPlayed,
                IsInstalled = scanned.IsInstalled
            });
        }

        return changed;
    }
}
