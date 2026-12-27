namespace Ludus.Domain;

public interface IPlatformRepository
{
    IReadOnlyList<Platform> List();
    Platform? Get(long id);
    long Add(Platform platform);
    void Update(Platform platform);
    void Delete(long id);
}

public interface ILibraryFolderRepository
{
    IReadOnlyList<LibraryFolder> List();
    LibraryFolder? Get(long id);
    long Add(LibraryFolder folder);
    void Update(LibraryFolder folder);
    void Delete(long id);
}

public interface IGameRepository
{
    IReadOnlyList<Game> List();
    Game? Get(long id);
    long Add(Game game);
    void Update(Game game);

    /// <summary>Reads, changes and saves in one step, so the scan, the downloads and the user do not undo each other.</summary>
    /// <returns>False when the game is gone or the change leaves it as it was.</returns>
    bool Modify(long id, Func<Game, Game> change);

    void Delete(long id);
}

public interface IExcludedProgramRepository
{
    IReadOnlyList<ExcludedProgram> List();
    ExcludedProgram? Get(long id);
    long Add(ExcludedProgram excluded);
    void Update(ExcludedProgram excluded);
    void Delete(long id);
}

public interface ITagRepository
{
    IReadOnlyList<Tag> List();
    Tag? Get(long id);
    long Add(Tag tag);
    void Update(Tag tag);
    void Delete(long id);

    IReadOnlyList<TagDecision> Decisions();
    void Decide(TagDecision decision);

    /// <summary>The games that Steam answered about, even if it had no tags for them.</summary>
    IReadOnlyList<GameSteamTags> SteamTagsOfGames();
    void SaveSteamTags(GameSteamTags tags);

    /// <param name="language">The name that Steam gives to it.</param>
    IReadOnlyList<SteamTag> SteamTags(string language);

    /// <summary>In the place of the ones there were in that language.</summary>
    void SaveSteamTags(string language, IReadOnlyList<SteamTag> tags);
}

/// <summary>The meters are the sensors that exist, so they are only shown, hidden and moved.</summary>
public interface IMeterRepository
{
    IReadOnlyList<Meter> List();
    void Update(Meter meter);
}

public interface ISettingsRepository
{
    AppSettings Get();
    AppSettings GetDefaults();
    void Save(AppSettings settings);
}

public interface IPinRepository
{
    PinState? Get();
    void Save(PinState state);
    void Delete();
}

/// <summary>Finds the installed games of one platform. Each new store is one more scanner.</summary>
public interface IGameScanner
{
    string PlatformCode { get; }

    /// <param name="known">Every folder of this platform; the disabled ones must be skipped.</param>
    /// <param name="games">Every detected game of this platform, installed or not.</param>
    ScanOutput Scan(IReadOnlyList<LibraryFolder> known, IReadOnlyList<Game> games);
}
