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

    public bool Modify(long id, Func<Game, Game> change)
    {
        if (Get(id) is not { } game || change(game) is var changed && changed == game) return false;
        Update(changed);
        return true;
    }

    public void Delete(long id) => _items.RemoveAll(g => g.Id == id);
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
