namespace Ludus.Domain;

/// <summary>Where the programs of the games are, to tell a game from any other program.</summary>
public static class GameFolders
{
    private const string PackagesFolder = @"\WindowsApps\";

    // Where the Start menu keeps the packages, whatever their version and drive.
    private const string AnyPackage = @"shell:AppsFolder\";

    private static readonly string[] Shortcuts = [".lnk", ".url"];

    // They stay open when the game ends, or without any game.
    private static readonly string[] Stores =
    [
        "steam.exe", "EpicGamesLauncher.exe", "Battle.net.exe", "Battle.net Launcher.exe", "GalaxyClient.exe", "EADesktop.exe", "EALauncher.exe",
        "Origin.exe", "UbisoftConnect.exe", "upc.exe", "Uplay.exe", "RiotClientServices.exe", "RiotClientUx.exe", "XboxPcApp.exe"
    ];

    private static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    // Where programs of all kinds are kept side by side.
    private static readonly string[] Shared =
    [
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\Downloads",
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
    ];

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

    /// <summary>
    /// Where the programs of one game run from: folders, or the program itself when its folder has other things too.
    /// Empty when it is not known, or when its store already counts its time.
    /// </summary>
    public static IReadOnlyList<string> Of(Game game, IReadOnlyList<LibraryFolder> folders, IReadOnlyList<Platform> platforms)
    {
        if (!game.IsDetected) return PlaceOfProgram(game.LaunchTarget, folders) is { } place ? [place] : [];

        var platform = platforms.FirstOrDefault(p => p.Id == game.PlatformId)?.Code;
        if (platform == Platforms.Steam) return [];

        List<string> found = [];
        // Windows may name the package of a game of Xbox, or the folder where its files are.
        if (platform == Platforms.Xbox && game.ExternalId is { } package) found.Add(AnyPackage + package);
        // A copied game is known by the name of its folder.
        var name = platform == Platforms.None ? game.ExternalId : game.FolderName;
        if (name is not null && folders.FirstOrDefault(f => f.Id == game.LibraryFolderId) is { } library)
        {
            found.Add($@"{FolderPath.Normalize(library.Path)}\{name}");
        }

        return found;
    }

    /// <returns>Null for what is not a game: a shortcut, a store or a program of Windows would count the whole day.</returns>
    private static string? PlaceOfProgram(string target, IReadOnlyList<LibraryFolder> folders)
    {
        var end = target.LastIndexOf('\\');
        if (target.Length <= 3 || target[1] != ':' || end <= 2) return null;
        if (Shortcuts.Any(s => target.EndsWith(s, StringComparison.OrdinalIgnoreCase))) return null;
        if (Stores.Contains(target[(end + 1)..], StringComparer.OrdinalIgnoreCase) || FolderPath.Contains(Windows, target)) return null;

        var folder = target[..end];
        var isShared = Shared.Any(s => FolderPath.AreSame(s, folder)) ||
            folders.Any(f => FolderPath.AreSame(f.Path, folder) || FolderPath.Contains(folder, f.Path));
        return isShared ? target : folder;
    }

    /// <summary>The games that those programs belong to.</summary>
    /// <param name="places">The ones of each game, from <see cref="Of"/>.</param>
    public static IReadOnlySet<long> Running(IReadOnlyList<(Game Game, string Place)> places, IEnumerable<string> programs)
    {
        // The deepest first: a game may be inside the folder of another.
        var byDepth = places.OrderByDescending(p => p.Place.Length).ToList();
        var running = new HashSet<long>();
        foreach (var group in programs.Select(p => (Program: p, Place: PlaceOf(p))).Where(p => p.Place is not null)
            .GroupBy(p => FolderPath.Normalize(p.Place!), StringComparer.OrdinalIgnoreCase))
        {
            var games = byDepth.Where(p => FolderPath.AreSame(p.Place, group.Key)).Select(p => p.Game).ToList();
            // Of several games in one folder, the one whose own program is open. Otherwise nothing tells them apart.
            var own = games.Where(g => group.Any(p => FolderPath.AreSame(p.Program, g.LaunchTarget))).ToList();
            running.UnionWith((own.Count > 0 ? own : games).Select(g => g.Id));
        }

        return running;

        string? PlaceOf(string program)
        {
            var inPackage = InPackage(program);
            var place = byDepth.FirstOrDefault(p => FolderPath.AreSame(p.Place, program) || Holds(p.Place, program, inPackage)).Place;
            var isInstaller = place is not null && FolderPath.Contains(place, program) && !GameFolder.IsProgramOf(place, program);
            return isInstaller ? null : place;
        }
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
