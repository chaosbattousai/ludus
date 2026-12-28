namespace Ludus.Domain;

/// <summary>Where games come from. A built-in one is tied to code; the user can add others for games added by hand.</summary>
/// <param name="Name">Empty when the program names it, in the language in use.</param>
public record Platform(long Id, string Code, string Name, bool IsEnabled, bool IsBuiltIn)
{
    /// <summary>The name to show.</summary>
    public string Title => Name.Length > 0 ? Name : Texts.Get("platforms.none");
}

/// <summary>A folder of games of one platform. A detected one is reported by the store itself.</summary>
public record LibraryFolder(long Id, long PlatformId, string Path, bool IsEnabled, bool IsDetected);

/// <param name="ExternalId">Id in its store; null for a game added by hand.</param>
/// <param name="StoreAttemptedAt">Last time the store was asked for something this game lacks.</param>
/// <param name="IsNsfwDecided">True once the user or the store settled the NSFW mark, so it is not asked again.</param>
/// <param name="IsTargetCustom">True when the user chose what a detected game opens, so no scan changes it.</param>
/// <param name="ProgramSearchedAt">UTC. Last time its folder was searched for the program to open; null for the rest.</param>
public record Game(
    long Id,
    long PlatformId,
    long? LibraryFolderId,
    string? ExternalId,
    string Name,
    bool IsNameCustom,
    string LaunchTarget,
    string? LaunchArguments,
    string? CoverFile,
    bool IsCoverCustom,
    DateTime? StoreAttemptedAt,
    DateTime? LastPlayed,
    bool IsInstalled,
    bool IsHidden,
    bool IsNsfw,
    bool IsNsfwDecided,
    bool IsDetected,
    bool IsTargetCustom,
    DateTime? ProgramSearchedAt)
{
    /// <summary>The folder of the game when its store names it apart: the online store may know it by that name.</summary>
    public string? FolderName { get; init; }

    public bool IsFavorite { get; init; }

    /// <summary>What Steam says of its games, and what Ludus counts of the rest.</summary>
    public long PlaySeconds { get; init; }
}

/// <summary>One group of the bar: cpu, gpu, ram or fps.</summary>
public record Meter(long Id, string Code, bool IsEnabled, int Position);

/// <summary>How the drawer orders its games. Favorites always go first.</summary>
public enum GameOrder { LastPlayed, Name, PlayTime }

/// <param name="MarkAdult">Whether new games that Steam labels as adult only are marked NSFW.</param>
/// <param name="CloseStoreWindow">Whether the window that a store opens when a game ends is closed.</param>
public record AppSettings(
    string? MonitorId,
    int Columns,
    int MeterIntervalSeconds,
    bool StartWithWindows,
    int MaxPinAttempts,
    int PinWaitSeconds,
    bool MarkAdult,
    bool CloseStoreWindow)
{
    /// <summary>The code of the language that the user chose, or null to follow Windows.</summary>
    public string? Language { get; init; }

    /// <summary>The one that the user chose, or null to follow Windows.</summary>
    public Theme? Theme { get; init; }

    public bool NowPlayingCompact { get; init; }

    public GameOrder Order { get; init; }

    /// <summary>How many of the tags that Steam gives to a game count, from the most voted.</summary>
    public int SteamTagLimit { get; init; } = 10;

    /// <summary>How long the summary of a game that ended stays in the bar; 0 for none.</summary>
    public int SummarySeconds { get; init; } = 15;

    /// <summary>Whether GitHub is asked for new versions.</summary>
    public bool CheckUpdates { get; init; } = true;
}

/// <summary>Part of the file name of programs that never start a game, such as installers.</summary>
public record ExcludedProgram(long Id, string Text);

/// <param name="LockedUntil">UTC.</param>
public record PinState(byte[] Hash, byte[] Salt, int Iterations, int FailedAttempts, DateTime? LockedUntil);

/// <param name="LaunchTarget">Null when the known one was kept without looking, so there is nothing new to save.</param>
/// <param name="ProgramSearchedAt">UTC; null when no program was searched.</param>
public record ScannedGame(string ExternalId, string Name, string? LaunchTarget, DateTime? LastPlayed, DateTime? ProgramSearchedAt = null)
{
    /// <inheritdoc cref="Game.FolderName"/>
    public string? FolderName { get; init; }

    /// <summary>Null when the store does not say.</summary>
    public long? PlaySeconds { get; init; }
}

/// <param name="WasRead">False when the folder could not be read, for example because its drive is missing.</param>
public record ScannedLibrary(string Path, bool WasRead, IReadOnlyList<ScannedGame> Games);

/// <param name="DetectedFolders">Null when the store's own list of folders could not be read.</param>
public record ScanOutput(IReadOnlyList<string>? DetectedFolders, IReadOnlyList<ScannedLibrary> Libraries);

/// <summary>What RivaTuner measured for one process. Times are ticks in milliseconds, which wrap.</summary>
public record RtssEntry(uint ProcessId, string Path, uint From, uint To, uint Frames);
