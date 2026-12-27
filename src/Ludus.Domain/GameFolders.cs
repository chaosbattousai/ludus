namespace Ludus.Domain;

/// <summary>Where the programs of the games are, to tell a game from any other program.</summary>
public static class GameFolders
{
    private const string PackagesFolder = @"\WindowsApps\";

    // Where the Start menu keeps the packages, whatever their version and drive.
    private const string AnyPackage = @"shell:AppsFolder\";

    private static readonly string[] Shortcuts = [".lnk", ".url"];

    public static IReadOnlyList<string> For(
        IReadOnlyList<Game> games, IReadOnlyList<LibraryFolder> folders, IReadOnlyList<Platform> platforms)
    {
        var steam = platforms.FirstOrDefault(p => p.Code == Platforms.Steam)?.Id;

        var xbox = platforms.FirstOrDefault(p => p.Code == Platforms.Xbox)?.Id;

        // The first Steam library also holds Steam itself, which draws frames too.
        var libraries = folders.Where(f => f.IsEnabled)
            .Select(f => FolderPath.Normalize(f.Path) + (f.PlatformId == steam ? @"\steamapps\common" : ""));

        // A program in the root of a drive would make the whole drive a game folder.
        var programs = games.Where(g => !g.IsDetected || g.IsTargetCustom)
            .Select(g => g.LaunchTarget)
            .Where(t => t.Length > 3 && t[1] == ':' && t.LastIndexOf('\\') > 2)
            .Select(t => t[..t.LastIndexOf('\\')]);
        
        // Windows runs the games of Xbox from the folder of their package, not from the one of the Xbox app.
        var packages = games.Where(g => g.IsDetected && g.PlatformId == xbox && g.ExternalId is not null).Select(g => AnyPackage + g.ExternalId);
        return libraries.Concat(programs).Concat(packages).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>The folder of one game, or null when it is not known, or when its store already counts its time.</summary>
    public static string? Of(Game game, IReadOnlyList<LibraryFolder> folders, IReadOnlyList<Platform> platforms)
    {
        var platform = platforms.FirstOrDefault(p => p.Id == game.PlatformId)?.Code;
        if (!game.IsDetected) return FolderOfProgram(game.LaunchTarget);
        if (platform == Platforms.Steam) return null;
        if (platform == Platforms.Xbox) return game.ExternalId is { } package ? AnyPackage + package : null;

        // A copied game is known by the name of its folder.
        var name = platform == Platforms.None ? game.ExternalId : game.FolderName;
        return name is not null && folders.FirstOrDefault(f => f.Id == game.LibraryFolderId) is { } library
            ? $@"{FolderPath.Normalize(library.Path)}\{name}"
            : null;
    }

    /// <returns>Null when the program is not in a folder of its own, or is a shortcut to one that is somewhere else.</returns>
    private static string? FolderOfProgram(string target) =>
        target.Length > 3 && target[1] == ':' && target.LastIndexOf('\\') is > 2 and var end &&
        !Shortcuts.Any(s => target.EndsWith(s, StringComparison.OrdinalIgnoreCase))
            ? target[..end]
            : null;

    /// <summary>The games that those programs belong to.</summary>
    /// <param name="folders">The one of each game.</param>
    public static IReadOnlySet<long> Running(IReadOnlyDictionary<long, string> folders, IEnumerable<string> programs)
    {
        // The deepest first: a game may be inside the folder of another.
        var byDepth = folders.OrderByDescending(f => f.Value.Length).ToList();
        var running = new HashSet<long>();
        foreach (var program in programs)
        {
            var inPackage = InPackage(program);
            var folder = byDepth.FirstOrDefault(f => Holds(f.Value, program, inPackage)).Value;
            if (folder is null || (inPackage is null && !GameFolder.IsProgramOf(folder, program))) continue;
            running.UnionWith(byDepth.Where(f => FolderPath.AreSame(f.Value, folder)).Select(f => f.Key));
        }

        return running;
    }

    /// <summary>Whether a running program is one of the games.</summary>
    public static bool Contain(IReadOnlyList<string> folders, string program)
    {
        var inPackage = InPackage(program);
        return folders.Any(f => Holds(f, program, inPackage));
    }

    private static bool Holds(string folder, string program, string? inPackage) =>
        FolderPath.Contains(folder, program) || (inPackage is not null && FolderPath.Contains(folder, inPackage));

    /// <summary>The same program inside <see cref="AnyPackage"/>, or null when it is not in a package.</summary>
    private static string? InPackage(string program)
    {
        var start = program.IndexOf(PackagesFolder, StringComparison.OrdinalIgnoreCase);
        if (start < 0) return null;

        var rest = program[(start + PackagesFolder.Length)..];
        var end = rest.IndexOf('\\');
        if (end < 0) return null;

        // Name_version_architecture_resources_publisher: only the first and the last do not change.
        var parts = rest[..end].Split('_');
        return $"{AnyPackage}{parts[0]}_{parts[^1]}{rest[end..]}";
    }
}
