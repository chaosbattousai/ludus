using Ludus.Domain;

namespace Ludus.Tests;

/// <summary>In-memory repositories that assign ids like the real ones.</summary>
internal sealed class FakePlatforms(params Platform[] seed) : IPlatformRepository
{
    private readonly List<Platform> _items = [.. seed];
    public IReadOnlyList<Platform> List() => [.. _items];
    public Platform? Get(long id) => _items.FirstOrDefault(p => p.Id == id);

    public long Add(Platform platform)
    {
        var id = _items.Count == 0 ? 1 : _items.Max(p => p.Id) + 1;
        _items.Add(platform with { Id = id });
        return id;
    }

    public void Update(Platform platform) => _items[_items.FindIndex(p => p.Id == platform.Id)] = platform;
    public void Delete(long id) => _items.RemoveAll(p => p.Id == id);
}

internal sealed class FakeFolders(FakeGames games, params LibraryFolder[] seed) : ILibraryFolderRepository
{
    private readonly List<LibraryFolder> _items = [.. seed];
    public IReadOnlyList<LibraryFolder> List() => [.. _items];
    public LibraryFolder? Get(long id) => _items.FirstOrDefault(f => f.Id == id);

    public long Add(LibraryFolder folder)
    {
        var id = _items.Count == 0 ? 1 : _items.Max(f => f.Id) + 1;
        _items.Add(folder with { Id = id });
        return id;
    }

    public void Update(LibraryFolder folder) => _items[_items.FindIndex(f => f.Id == folder.Id)] = folder;

    public void Delete(long id)
    {
        _items.RemoveAll(f => f.Id == id);
        foreach (var game in games.List().Where(g => g.LibraryFolderId == id)) games.Update(game with { LibraryFolderId = null });
    }
}

internal sealed class FakeGames(params Game[] seed) : IGameRepository
{
    private readonly List<Game> _items = [.. seed];

    /// <summary>Runs once, after the next list is taken: what the user does while a slow task holds old data.</summary>
    public Action? AfterList { get; set; }

    public IReadOnlyList<Game> List()
    {
        IReadOnlyList<Game> copy = [.. _items];
        var action = AfterList;
        AfterList = null;
        action?.Invoke();
        return copy;
    }

    public Game? Get(long id) => _items.FirstOrDefault(g => g.Id == id);

    public long Add(Game game)
    {
        var id = _items.Count == 0 ? 1 : _items.Max(g => g.Id) + 1;
        _items.Add(game with { Id = id });
        return id;
    }

    public void Update(Game game) => _items[_items.FindIndex(g => g.Id == game.Id)] = game;

    /// <summary>What saving throws, for a game.</summary>
    public Func<long, Exception?>? Failure { get; set; }

    public bool Modify(long id, Func<Game, Game> change)
    {
        if (Failure?.Invoke(id) is { } failure) throw failure;
        if (Get(id) is not { } game || change(game) is var changed && changed == game) return false;
        Update(changed);
        return true;
    }

    public void Delete(long id) => _items.RemoveAll(g => g.Id == id);
}

internal sealed class FakeTags(params Tag[] seed) : ITagRepository
{
    private readonly List<Tag> _items = [.. seed];
    private readonly Dictionary<(long, long), TagDecision> _decisions = [];
    private readonly Dictionary<long, GameSteamTags> _ofGames = [];
    private readonly Dictionary<string, IReadOnlyList<SteamTag>> _names = [];

    public IReadOnlyList<Tag> List() => [.. _items];
    public Tag? Get(long id) => _items.FirstOrDefault(t => t.Id == id);

    public long Add(Tag tag)
    {
        var id = _items.Count == 0 ? 1 : _items.Max(t => t.Id) + 1;
        _items.Add(tag with { Id = id });
        return id;
    }

    public void Update(Tag tag) => _items[_items.FindIndex(t => t.Id == tag.Id)] = tag;

    public void Delete(long id)
    {
        _items.RemoveAll(t => t.Id == id);
        foreach (var key in _decisions.Keys.Where(k => k.Item2 == id).ToList()) _decisions.Remove(key);
    }

    public IReadOnlyList<TagDecision> Decisions() => [.. _decisions.Values];
    public void Decide(TagDecision decision) => _decisions[(decision.GameId, decision.TagId)] = decision;
    public IReadOnlyList<GameSteamTags> SteamTagsOfGames() => [.. _ofGames.Values];
    public void SaveSteamTags(GameSteamTags tags) => _ofGames[tags.GameId] = tags;
    public IReadOnlyList<SteamTag> SteamTags(string language) => _names.GetValueOrDefault(language) ?? [];
    public void SaveSteamTags(string language, IReadOnlyList<SteamTag> tags) => _names[language] = tags;
}

internal sealed class FakeExclusions(params string[] seed) : IExcludedProgramRepository
{
    private readonly List<ExcludedProgram> _items = [.. seed.Select((text, i) => new ExcludedProgram(i + 1, text))];
    public IReadOnlyList<ExcludedProgram> List() => [.. _items];
    public ExcludedProgram? Get(long id) => _items.FirstOrDefault(e => e.Id == id);

    public long Add(ExcludedProgram excluded)
    {
        var id = _items.Count == 0 ? 1 : _items.Max(e => e.Id) + 1;
        _items.Add(excluded with { Id = id });
        return id;
    }

    public void Update(ExcludedProgram excluded) => _items[_items.FindIndex(e => e.Id == excluded.Id)] = excluded;
    public void Delete(long id) => _items.RemoveAll(e => e.Id == id);
}

internal sealed class FakeSessions(params PlaySession[] seed) : IPlaySessionRepository
{
    private readonly List<PlaySession> _items = [.. seed];

    /// <summary>What saving throws.</summary>
    public Exception? Failure { get; set; }

    public IReadOnlyList<PlaySession> List() => [.. _items.OrderByDescending(s => s.StartedAt)];
    public IReadOnlyList<PlaySession> Between(DateTime from, DateTime to) => [.. List().Where(s => s.StartedAt >= from && s.StartedAt < to)];
    public PlaySession? Get(long id) => _items.FirstOrDefault(s => s.Id == id);

    public long Add(PlaySession session)
    {
        if (Failure is { } failure) throw failure;
        var id = _items.Count == 0 ? 1 : _items.Max(s => s.Id) + 1;
        _items.Add(session with { Id = id });
        return id;
    }

    public void Update(PlaySession session) => _items[_items.FindIndex(s => s.Id == session.Id)] = session;

    public void Extend(long id, long gameId, DateTime endedAt, long seconds)
    {
        if (Failure is { } failure) throw failure;
        if (Get(id) is { } session && session.GameId == gameId) Update(session with { EndedAt = endedAt, Seconds = session.Seconds + seconds });
    }

    public void Delete(long id) => _items.RemoveAll(s => s.Id == id);
}
