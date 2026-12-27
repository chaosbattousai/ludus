using Ludus.Domain;

namespace Ludus.Tests;

public class TagServiceTests
{
    private static readonly DateTime Start = new(2026, 12, 27, 12, 0, 0);

    private sealed class FakeSource : IStoreTags
    {
        public Dictionary<string, IReadOnlyList<long>> Tags { get; } = [];
        public bool IsOffline { get; set; }
        public List<string> Requests { get; } = [];
        public List<string> Languages { get; } = [];
        public IReadOnlyList<SteamTag> Names { get; set; } = [new(19, "Acción"), new(21, "Aventura")];

        public Task<IReadOnlyDictionary<string, IReadOnlyList<long>>?> GetTags(IReadOnlyList<string> appIds, CancellationToken ct)
        {
            Requests.Add(string.Join(",", appIds));
            return Task.FromResult<IReadOnlyDictionary<string, IReadOnlyList<long>>?>(
                IsOffline ? null : appIds.Where(Tags.ContainsKey).ToDictionary(id => id, id => Tags[id]));
        }

        public Task<IReadOnlyList<SteamTag>?> GetNames(string language, CancellationToken ct)
        {
            Languages.Add(language);
            return Task.FromResult(IsOffline ? null : Names);
        }
    }

    private sealed class FakeStore : IStoreClient
    {
        public Dictionary<string, string> Ids { get; } = [];
        public List<string> Searched { get; } = [];

        public Task<string?> FindAppId(string name, CancellationToken ct)
        {
            Searched.Add(name);
            return Task.FromResult(Ids.GetValueOrDefault(name));
        }

        public Task<StoreDetails?> GetDetails(string appId, CancellationToken ct) => throw new NotSupportedException();
        public Task<byte[]?> Download(string url, CancellationToken ct) => throw new NotSupportedException();
        public string DirectCoverUrl(string appId) => throw new NotSupportedException();
    }

    private readonly FakeSource _source = new();
    private readonly FakeStore _store = new();
    private readonly FakeTags _tags = new();
    private readonly FakeClock _clock = new(Start);
    private TagService? _service;

    private Task<bool> Fill(params Game[] games) =>
        (_service ??= new TagService(new FakeGames(games), new FakePlatforms(Make.Steam, Make.None), _tags, _store, _source, _clock)).FillMissing("spanish", default);

    private IReadOnlyList<long>? Of(long game) => _tags.SteamTagsOfGames().SingleOrDefault(g => g.GameId == game)?.SteamTagIds;

    [Fact]
    public async Task The_games_of_Steam_go_in_one_request_without_looking_them_up()
    {
        _source.Tags["10"] = [19, 21];
        _source.Tags["11"] = [21];
        Assert.True(await Fill(Make.SteamGame(10, "One"), Make.SteamGame(11, "Two"), Make.SteamGame(12, "Gone", installed: false)));
        Assert.Equal(["10,11"], _source.Requests);
        Assert.Empty(_store.Searched);
        Assert.Equal([19L, 21L], Of(10)!);
        Assert.Equal([21L], Of(11)!);
        Assert.Null(Of(12));
    }

    [Fact]
    public async Task The_rest_are_looked_up_by_name_and_then_by_folder()
    {
        _store.Ids["One"] = "100";
        _store.Ids["Two Folder"] = "200";
        _source.Tags["100"] = [19];
        _source.Tags["200"] = [21];
        await Fill(Make.ManualGame(3, "Unknown"), Make.ManualGame(1, "One"), Make.ManualGame(2, "2") with { FolderName = "Two Folder" });
        Assert.Equal(["Unknown", "One", "2", "Two Folder"], _store.Searched);
        Assert.Equal([19L], Of(1)!);
        Assert.Equal([21L], Of(2)!);
        Assert.Empty(Of(3)!);
    }

    [Fact]
    public async Task A_game_with_tags_is_asked_again_after_30_days()
    {
        _source.Tags["10"] = [19];
        var game = Make.SteamGame(10, "One");
        await Fill(game);
        _clock.Advance(TimeSpan.FromDays(29));
        Assert.False(await Fill(game));
        Assert.Single(_source.Requests);

        _clock.Advance(TimeSpan.FromDays(1));
        _source.Tags["10"] = [21];
        Assert.True(await Fill(game));
        Assert.Equal([21L], Of(10)!);
    }

    [Fact]
    public async Task A_game_without_tags_is_asked_again_after_24_hours()
    {
        var game = Make.ManualGame(1, "Unknown");
        await Fill(game);
        _clock.Advance(TimeSpan.FromHours(23));
        await Fill(game);
        Assert.Single(_store.Searched);
        _clock.Advance(TimeSpan.FromHours(1));
        await Fill(game);
        Assert.Equal(2, _store.Searched.Count);
    }

    [Fact]
    public async Task Without_answer_the_tags_stay_and_it_is_asked_again_soon()
    {
        _source.Tags["10"] = [19];
        var game = Make.SteamGame(10, "One");
        await Fill(game);
        _clock.Advance(TimeSpan.FromDays(40));
        _source.IsOffline = true;
        Assert.False(await Fill(game));
        Assert.Equal([19L], Of(10)!);

        // Opening the drawer again and again does not ask each time.
        await Fill(game);
        Assert.Equal(2, _source.Requests.Count);

        _source.IsOffline = false;
        _source.Tags["10"] = [21];
        _clock.Advance(TimeSpan.FromMinutes(10));
        Assert.True(await Fill(game));
        Assert.Equal([21L], Of(10)!);
    }

    [Fact]
    public async Task Being_offline_is_not_taken_for_a_game_that_Steam_does_not_know()
    {
        _source.IsOffline = true;
        await Fill(Make.ManualGame(1, "One"));
        Assert.Null(Of(1));
    }

    [Fact]
    public async Task A_game_that_Steam_no_longer_has_keeps_its_tags()
    {
        _source.Tags["10"] = [19];
        _source.Tags["11"] = [21];
        var games = new[] { Make.SteamGame(10, "One"), Make.SteamGame(11, "Two") };
        await Fill(games);
        _clock.Advance(TimeSpan.FromDays(31));
        _source.Tags.Remove("10");
        _source.Tags["11"] = [];
        Assert.False(await Fill(games));
        Assert.Equal([19L], Of(10)!);
        Assert.Equal([21L], Of(11)!);
    }

    [Fact]
    public async Task A_failed_lookup_does_not_put_off_the_game_for_30_days()
    {
        _store.Ids["One"] = "100";
        _source.Tags["100"] = [19];
        _source.Tags["10"] = [19];
        var games = new[] { Make.ManualGame(1, "One"), Make.SteamGame(10, "Two") };
        await Fill(games);
        _clock.Advance(TimeSpan.FromDays(31));
        _store.Ids.Clear();
        await Fill(games);
        Assert.Equal([19L], Of(1)!);

        _store.Ids["One"] = "100";
        _source.Tags["100"] = [21];
        _clock.Advance(TimeSpan.FromHours(24));
        await Fill(games);
        Assert.Equal([21L], Of(1)!);
    }

    [Fact]
    public async Task A_game_that_Steam_does_not_know_makes_nothing_else_wait()
    {
        _store.Ids["New"] = "100";
        _source.Tags["100"] = [19];
        var games = new FakeGames(Make.ManualGame(1, "Unknown"));
        var service = new TagService(games, new FakePlatforms(Make.Steam, Make.None), _tags, _store, _source, _clock);
        await service.FillMissing("spanish", default);
        games.Add(Make.ManualGame(0, "New"));
        Assert.True(await service.FillMissing("spanish", default));
    }

    [Fact]
    public async Task Names_that_did_not_come_are_asked_for_later_and_one_that_Steam_does_not_name_not_each_time()
    {
        _source.Tags["10"] = [19, 77];
        var game = Make.SteamGame(10, "One");
        await Fill(game);
        await Fill(game);
        Assert.Single(_source.Languages);
        _clock.Advance(TimeSpan.FromHours(24));
        _source.IsOffline = true;
        await Fill(game);
        await Fill(game);
        Assert.Equal(2, _source.Languages.Count);
        _source.IsOffline = false;
        _source.Names = [new(19, "Acción"), new(77, "Nueva")];
        _clock.Advance(TimeSpan.FromMinutes(10));
        await Fill(game);
        Assert.Equal(2, _tags.SteamTags("spanish").Count);
    }

    [Fact]
    public async Task The_names_are_asked_for_once_and_again_for_one_that_is_new()
    {
        _source.Tags["10"] = [19];
        var game = Make.SteamGame(10, "One");
        await Fill(game);
        await Fill(game);
        Assert.Equal(["spanish"], _source.Languages);
        Assert.Equal(_source.Names, _tags.SteamTags("spanish"));

        _clock.Advance(TimeSpan.FromDays(31));
        _source.Tags["10"] = [19, 77];
        _source.Names = [.. _source.Names, new SteamTag(77, "Nueva")];
        await Fill(game);
        Assert.Equal(["spanish", "spanish"], _source.Languages);
        Assert.Equal(3, _tags.SteamTags("spanish").Count);
    }
}
