namespace Ludus.Domain;

/// <summary>Where the programs of the games are, to tell a game from any other program.</summary>
public static class GameFolders
{
    private const string PackagesFolder = @"\WindowsApps\";
    private const string SteamCommon = @"\steamapps\common";

    // Where the Start menu keeps the packages, whatever their version and drive.
    private const string AnyPackage = @"shell:AppsFolder\";

    private static readonly string[] Shortcuts = [".lnk", ".url"];
    private static readonly char[] InvalidFolderCharacters = Path.GetInvalidFileNameChars();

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
            .Select(f => FolderPath.Normalize(f.Path) + (f.PlatformId == steam ? SteamCommon : ""));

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

    /// <summary>Whether the hours of the game are the ones that its store says.</summary>
    public static bool IsTimedByStore(Game game, IReadOnlyList<Platform> platforms) =>
        game.IsDetected && platforms.Any(p => p.Id == game.PlatformId && p.Code == Platforms.Steam);

    /// <summary>Where a game can be recognized as running, including games whose store counts their time.</summary>
    public static IReadOnlyList<string> ForSession(
        Game game, IReadOnlyList<LibraryFolder> folders, IReadOnlyList<Platform> platforms, bool includeDisabled = false)
    {
        if (!IsTimedByStore(game, platforms)) return Of(game, folders, platforms);

        var library = folders.FirstOrDefault(f => f.Id == game.LibraryFolderId && f.PlatformId == game.PlatformId && (includeDisabled || f.IsEnabled));
        return library is not null && SteamGamePath(library.Path, game.FolderName) is { } path ? [path] : [];
    }

    /// <summary>The relative directory Steam records, with Windows separators.</summary>
    public static string? SteamInstallDirectory(string? directory)
    {
        if (string.IsNullOrEmpty(directory)) return null;

        var relative = directory.Replace('/', '\\');
        return relative.Split('\\').All(part => part.Length > 0 && !part.EndsWith('.') && !part.EndsWith(' ') &&
            part.IndexOfAny(InvalidFolderCharacters) < 0) ? relative : null;
    }

    internal static string? SteamGamePath(string library, string? directory) =>
        SteamInstallDirectory(directory) is { } name ? $@"{FolderPath.Normalize(library)}{SteamCommon}\{name}" : null;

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
    public static IReadOnlySet<long> Running(IReadOnlyList<(Game Game, string Place)> places, IEnumerable<string> programs) =>
        Running(places, programs, requireUnique: false);

    /// <summary>Games that can be identified unambiguously from the paths of running programs.</summary>
    public static IReadOnlySet<long> RunningForSession(IReadOnlyList<(Game Game, string Place)> places, IEnumerable<string> programs) =>
        Running(places, programs, requireUnique: true);

    private static IReadOnlySet<long> Running(
        IReadOnlyList<(Game Game, string Place)> places, IEnumerable<string> programs, bool requireUnique)
    {
        // The deepest first: a game may be inside the folder of another.
        var byDepth = places.OrderByDescending(p => p.Place.Length).ToList();
        // A store entry may also have a manual shortcut, even in a deeper subfolder.
        var detected = requireUnique ? byDepth.Where(p => p.Game.IsDetected).ToList() : [];
        var manual = requireUnique ? byDepth.Where(p => !p.Game.IsDetected).ToList() : [];
        var running = new HashSet<long>();
        foreach (var group in programs.Select(p => (Program: p, Place: PlaceOf(p))).Where(p => p.Place is not null)
            .GroupBy(p => FolderPath.Normalize(p.Place!), StringComparer.OrdinalIgnoreCase))
        {
            var games = byDepth.Where(p => FolderPath.AreSame(p.Place, group.Key)).Select(p => p.Game).ToList();
            var own = games.Where(g => group.Any(p => FolderPath.AreSame(p.Program, g.LaunchTarget))).ToList();
            if (own.Count == 0)
            {
                // A program in a shared folder does not identify any one game on its own.
                if (!requireUnique || games.Count == 1) running.UnionWith(games.Select(g => g.Id));
                continue;
            }

            IEnumerable<Game> recognized = requireUnique
                ? own.GroupBy(g => FolderPath.Normalize(g.LaunchTarget), StringComparer.OrdinalIgnoreCase)
                    .Where(matches => matches.Count() == 1).Select(matches => matches.First())
                : own;
            running.UnionWith(recognized.Select(g => g.Id));
        }

        return running;

        string? PlaceOf(string program)
        {
            if (requireUnique && Stores.Contains(Path.GetFileName(program), StringComparer.OrdinalIgnoreCase)) return null;

            var inPackage = InPackage(program);
            var place = byDepth.FirstOrDefault(p => FolderPath.AreSame(p.Place, program) || Holds(p.Place, program, inPackage)).Place;
            if (place is not null && manual.Any(p => FolderPath.AreSame(p.Place, program) || Holds(p.Place, program, inPackage)) &&
                detected.Any(p => Holds(p.Place, program, inPackage))) return null;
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
