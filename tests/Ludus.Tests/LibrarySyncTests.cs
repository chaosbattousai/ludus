using Ludus.Domain;

namespace Ludus.Tests;

public class LibrarySyncTests
{
    private sealed class OneAdultGame : IGameScanner, IStoreClient, IStoreTags, ICoverFiles
    {
        public string PlatformCode => "steam";
        public ScanOutput Scan(IReadOnlyList<LibraryFolder> known, IReadOnlyList<Game> games) =>
            new([@"C:\Steam"], [new ScannedLibrary(@"C:\Steam", true, [new ScannedGame("10", "Adult", "steam://rungameid/10", null)])]);

        public Task<string?> FindAppId(string name, CancellationToken ct) => Task.FromResult<string?>(null);
        public Task<StoreDetails?> GetDetails(string appId, CancellationToken ct) => Task.FromResult<StoreDetails?>(new(null, true));
        public Task<byte[]?> Download(string url, CancellationToken ct) => Task.FromResult<byte[]?>(null);
        public string DirectCoverUrl(string appId) => appId;

        public Task<IReadOnlyDictionary<string, IReadOnlyList<long>>?> GetTags(IReadOnlyList<string> appIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, IReadOnlyList<long>>?>(new Dictionary<string, IReadOnlyList<long>> { ["10"] = [19] });
        public Task<IReadOnlyList<SteamTag>?> GetNames(string language, CancellationToken ct) => Task.FromResult<IReadOnlyList<SteamTag>?>([new(19, language)]);

        public string? CopyFromSteam(long gameId, string appId) => "1.jpg";
        public string? Save(long gameId, byte[] image) => null;
        public string? Import(long gameId, string path) => null;
        public string PathOf(string file) => file;
        public void Delete(string file) { }
    }

    [Fact]
    public async Task A_new_adult_game_is_never_in_the_open_list_at_any_step()
    {
        var games = new FakeGames();
        var platforms = new FakePlatforms(Make.Steam);
        var folders = new FakeFolders(games);
        var store = new OneAdultGame();
        var tags = new FakeTags();
        var sync = new LibrarySync(
            new LibraryService([store], platforms, folders, games, new FakeSettings()),
            new CoverService(games, platforms, store, store, new FakeSettings(), TimeProvider.System),
            new TagService(games, platforms, tags, store, store, TimeProvider.System));

        var steps = new List<int>();
        int Listed(bool nsfw) => GameFilter.ForDrawer(games.List(), platforms.List(), folders.List(), "", nsfw).Count;
        await sync.Run(() => steps.Add(Listed(nsfw: false)));

        Assert.Equal([0, 0, 0], steps);
        Assert.Equal(1, Listed(nsfw: true));
        Assert.Equal("1.jpg", games.List()[0].CoverFile);
        Assert.Equal([19L], tags.SteamTagsOfGames()[0].SteamTagIds);
        Assert.Equal([new SteamTag(19, "spanish")], tags.SteamTags("spanish"));

        steps.Clear();
        await sync.Run(() => steps.Add(0));
        Assert.Empty(steps);
    }
}
