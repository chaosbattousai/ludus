using System.IO;
using Ludus.Data;
using Ludus.Domain;

namespace Ludus.Tests;

public sealed class CoverServiceTests : IDisposable
{
    private const string Direct = "direct/10";
    private const string Header = "header/10";

    private sealed class FakeStore : IStoreClient
    {
        public Dictionary<string, byte[]> Images { get; } = [];
        public Dictionary<string, StoreDetails> Details { get; } = [];
        public Dictionary<string, string> Ids { get; } = [];
        public List<string> Calls { get; } = [];
        public Action? DuringRequest { get; set; }

        public Task<string?> FindAppId(string name, CancellationToken ct) =>
            Answer($"find {name}", Ids.GetValueOrDefault(name));

        public Task<StoreDetails?> GetDetails(string appId, CancellationToken ct) =>
            Answer($"details {appId}", Details.GetValueOrDefault(appId));

        public Task<byte[]?> Download(string url, CancellationToken ct) => Answer(url, Images.GetValueOrDefault(url));

        public string DirectCoverUrl(string appId) => $"direct/{appId}";

        private async Task<T?> Answer<T>(string call, T? value)
        {
            Calls.Add(call);
            await Task.Yield();
            DuringRequest?.Invoke();
            return value;
        }
    }

    private readonly TempFolder _temp = new();
    private readonly FakeStore _store = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 26, 12, 0, 0));
    private readonly CoverFiles _files;
    private readonly FakeSettings _settings = new();
    private FakeGames _games = new();

    public CoverServiceTests() => _files = new CoverFiles(_temp.Path("covers"), () => _temp.Path("Steam"));

    public void Dispose() => _temp.Dispose();

    private Task<bool> Fill() =>
        new CoverService(_games, new FakePlatforms(Make.Steam, Make.None), _store, _files, _settings, _clock)
            .FillMissing(CancellationToken.None);

    /// <summary>A detected Steam game with its mark already settled, so only the cover is missing.</summary>
    private static Game Undressed => Make.SteamGame(10, "Ten") with { IsNsfwDecided = true };

    private Game Stored => _games.Get(10)!;

    private DateTime Now => _clock.GetLocalNow().DateTime;

    private byte[] Cover => File.ReadAllBytes(_files.PathOf(Stored.CoverFile!));

    private void LocalCopy(byte[] image) => _temp.Write(@"Steam\appcache\librarycache\10\header.jpg", image);

    [Fact]
    public async Task An_adult_mark_is_told_before_the_cover_is_downloaded()
    {
        _games = new FakeGames(Make.SteamGame(10, "Ten"));
        _store.Details["10"] = new StoreDetails(Header, true);
        _store.Images[Direct] = Images.Jpeg(2);
        var requestsWhenTold = -1;
        await new CoverService(_games, new FakePlatforms(Make.Steam, Make.None), _store, _files, _settings, _clock)
            .FillMissing(CancellationToken.None, () =>
            {
                if (requestsWhenTold < 0 && Stored.IsNsfw) requestsWhenTold = _store.Calls.Count;
            });
        Assert.Equal(["details 10", Direct], _store.Calls);
        Assert.Equal(1, requestsWhenTold);
    }

    [Fact]
    public async Task The_local_copy_makes_no_request()
    {
        _games = new FakeGames(Undressed);
        LocalCopy(Images.Jpeg(1));

        Assert.True(await Fill());

        Assert.Equal(Images.Jpeg(1), Cover);
        Assert.Empty(_store.Calls);
        Assert.Null(Stored.StoreAttemptedAt);
    }

    [Fact]
    public async Task Then_the_direct_address_without_asking_for_details()
    {
        _games = new FakeGames(Undressed);
        _store.Images[Direct] = Images.Jpeg(2);

        Assert.True(await Fill());

        Assert.Equal(Images.Jpeg(2), Cover);
        Assert.Equal([Direct], _store.Calls);
    }

    [Fact]
    public async Task Then_the_header_of_the_details()
    {
        _games = new FakeGames(Undressed);
        _store.Details["10"] = new StoreDetails(Header, false);
        _store.Images[Header] = Images.Png(3);

        Assert.True(await Fill());

        Assert.Equal(Images.Png(3), Cover);
        Assert.Equal([Direct, "details 10", Header], _store.Calls);
    }

    [Fact]
    public async Task A_body_that_is_not_an_image_is_not_a_cover()
    {
        _games = new FakeGames(Undressed);
        _store.Images[Direct] = "<html>portal</html>"u8.ToArray();

        Assert.False(await Fill());

        Assert.Null(Stored.CoverFile);
        Assert.Equal(Now, Stored.StoreAttemptedAt);
    }

    [Fact]
    public async Task A_failure_waits_24_hours()
    {
        _games = new FakeGames(Undressed);
        Assert.False(await Fill());
        var requests = _store.Calls.Count;

        _clock.Advance(TimeSpan.FromHours(23));
        await Fill();
        Assert.Equal(requests, _store.Calls.Count);

        _clock.Advance(TimeSpan.FromHours(1));
        await Fill();
        Assert.Equal(requests * 2, _store.Calls.Count);
        Assert.Equal(Now, Stored.StoreAttemptedAt);
    }

    [Fact]
    public async Task The_local_copy_is_tried_even_while_waiting()
    {
        _games = new FakeGames(Undressed with { IsNsfwDecided = false, StoreAttemptedAt = Now });
        LocalCopy(Images.Jpeg(1));

        Assert.True(await Fill());

        Assert.Equal("10.jpg", Stored.CoverFile);
        Assert.Empty(_store.Calls);
    }

    [Fact]
    public async Task A_custom_cover_is_never_replaced()
    {
        _games = new FakeGames(
            Undressed with { CoverFile = "10.png", IsCoverCustom = true },
            Undressed with { Id = 11, ExternalId = "11", IsCoverCustom = true });
        LocalCopy(Images.Jpeg(1));

        Assert.False(await Fill());

        Assert.Equal("10.png", Stored.CoverFile);
        Assert.Null(_games.Get(11)!.CoverFile);
        Assert.Empty(_store.Calls);
    }

    [Fact]
    public async Task A_game_not_installed_is_left_alone()
    {
        _games = new FakeGames(Make.SteamGame(10, "Ten", installed: false));
        LocalCopy(Images.Jpeg(1));

        Assert.False(await Fill());

        Assert.Null(Stored.CoverFile);
        Assert.Empty(_store.Calls);
    }

    [Fact]
    public async Task A_game_by_hand_is_searched_by_its_name()
    {
        _games = new FakeGames(Make.ManualGame(10, "SunnyCafe"));
        _store.Ids["SunnyCafe"] = "99";
        _store.Images["direct/99"] = Images.Jpeg(4);

        Assert.True(await Fill());

        Assert.Equal("10.jpg", Stored.CoverFile);
        Assert.Equal(["find SunnyCafe", "direct/99"], _store.Calls);
    }

    [Fact]
    public async Task Without_a_match_the_name_of_the_folder_is_searched()
    {
        _games = new FakeGames(Make.ManualGame(10, "RE2") with { FolderName = "RESIDENT EVIL 2" });
        _store.Ids["RESIDENT EVIL 2"] = "99";
        _store.Images["direct/99"] = Images.Jpeg(4);

        Assert.True(await Fill());

        Assert.Equal(["find RE2", "find RESIDENT EVIL 2", "direct/99"], _store.Calls);
    }

    [Fact]
    public async Task A_folder_with_the_same_name_is_not_searched_again()
    {
        _games = new FakeGames(Make.ManualGame(10, "Replaced") with { FolderName = "Replaced" });

        Assert.False(await Fill());

        Assert.Equal(["find Replaced"], _store.Calls);
    }

    [Fact]
    public async Task A_game_by_hand_without_a_match_keeps_no_cover()
    {
        _games = new FakeGames(Make.ManualGame(10, "Homebrew"));

        Assert.False(await Fill());

        Assert.Null(Stored.CoverFile);
        Assert.Equal(Now, Stored.StoreAttemptedAt);
        Assert.Equal(["find Homebrew"], _store.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_store_settles_the_nsfw_mark_with_one_request(bool adult)
    {
        _games = new FakeGames(Make.SteamGame(10, "Ten"));
        _store.Details["10"] = new StoreDetails(Header, adult);
        _store.Images[Header] = Images.Jpeg(5);

        Assert.True(await Fill());

        Assert.Equal((adult, true), (Stored.IsNsfw, Stored.IsNsfwDecided));
        Assert.Equal("10.jpg", Stored.CoverFile);
        Assert.Single(_store.Calls, "details 10");
        Assert.Null(Stored.StoreAttemptedAt);
    }

    [Fact]
    public async Task The_mark_of_another_store_is_found_by_the_name_of_the_folder()
    {
        _games = new FakeGames(Make.SteamGame(10, "Mine") with { PlatformId = Make.Xbox.Id, FolderName = "Ten" });
        _store.Ids["Ten"] = "99";
        _store.Details["99"] = new StoreDetails(Header, true);

        Assert.True(await Fill());

        Assert.Equal((true, true), (Stored.IsNsfw, Stored.IsNsfwDecided));
    }

    [Fact]
    public async Task Without_an_answer_the_mark_waits_24_hours()
    {
        _games = new FakeGames(Make.SteamGame(10, "Ten") with { CoverFile = "10.jpg" });

        Assert.False(await Fill());
        await Fill();

        Assert.False(Stored.IsNsfwDecided);
        Assert.Equal(Now, Stored.StoreAttemptedAt);
        Assert.Equal(["details 10"], _store.Calls);
    }

    [Fact]
    public async Task A_mark_made_by_the_user_is_never_asked()
    {
        _games = new FakeGames(Undressed with { CoverFile = "10.jpg", IsNsfw = true });

        await Fill();

        Assert.Empty(_store.Calls);
    }

    private static Game Copied => Make.FolderGame(10, "SunnyCafe", @"J:\Games\SunnyCafe\a.exe");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_folder_game_gets_cover_and_mark_with_one_search(bool adult)
    {
        _games = new FakeGames(Copied);
        _store.Ids["SunnyCafe"] = "99";
        _store.Details["99"] = new StoreDetails(Header, adult);
        _store.Images[Header] = Images.Jpeg(4);

        Assert.True(await Fill());

        Assert.Equal((adult, true, "10.jpg"), (Stored.IsNsfw, Stored.IsNsfwDecided, Stored.CoverFile));
        Assert.Equal(["find SunnyCafe", "details 99", "direct/99", Header], _store.Calls);
        Assert.Null(Stored.StoreAttemptedAt);
    }

    [Fact]
    public async Task A_folder_game_the_store_does_not_know_is_not_marked_and_waits()
    {
        _games = new FakeGames(Copied);

        await Fill();
        await Fill();

        Assert.Equal((false, false, Now), (Stored.IsNsfw, Stored.IsNsfwDecided, Stored.StoreAttemptedAt!.Value));
        Assert.Equal(["find SunnyCafe"], _store.Calls);
    }

    [Fact]
    public async Task A_folder_game_marked_by_the_user_only_gets_its_cover()
    {
        _games = new FakeGames(Copied with { IsNsfw = true, IsNsfwDecided = true });
        _store.Ids["SunnyCafe"] = "99";
        _store.Images["direct/99"] = Images.Jpeg(4);

        await Fill();

        Assert.True(Stored.IsNsfw);
        Assert.Equal(["find SunnyCafe", "direct/99"], _store.Calls);
    }

    [Fact]
    public async Task With_marking_off_the_store_is_not_asked_for_it()
    {
        _settings.Save(FakeSettings.Seed with { MarkAdult = false });
        _games = new FakeGames(Make.SteamGame(10, "Ten") with { CoverFile = "10.jpg" });

        Assert.False(await Fill());

        Assert.Empty(_store.Calls);
        Assert.Null(Stored.StoreAttemptedAt);
    }

    [Fact]
    public async Task What_the_user_changes_during_a_request_is_kept()
    {
        _games = new FakeGames(Make.SteamGame(10, "Ten"));
        _store.Details["10"] = new StoreDetails(Header, true);
        _store.Images[Direct] = Images.Jpeg(6);
        _store.DuringRequest = () =>
        {
            _store.DuringRequest = null;
            var mine = _files.Save(10, Images.Jpeg(7));
            _games.Update(Stored with
            {
                IsHidden = true, IsNsfw = false, IsNsfwDecided = true, CoverFile = mine, IsCoverCustom = true
            });
        };

        await Fill();

        Assert.Equal((true, false, true), (Stored.IsHidden, Stored.IsNsfw, Stored.IsCoverCustom));
        Assert.Equal(Images.Jpeg(7), Cover);
        Assert.Null(Stored.StoreAttemptedAt);
    }

    [Fact]
    public async Task A_game_deleted_during_a_request_leaves_no_cover_behind()
    {
        _games = new FakeGames(Undressed);
        _store.Images[Direct] = Images.Jpeg(6);
        _store.DuringRequest = () => _games.Delete(10);

        Assert.False(await Fill());

        Assert.Empty(_games.List());
        Assert.False(File.Exists(_files.PathOf("10.jpg")));
    }

    [Fact]
    public async Task Overlapping_calls_ask_the_store_one_at_a_time()
    {
        _games = new FakeGames(Undressed);
        _store.Images[Direct] = Images.Jpeg(2);
        var service = new CoverService(_games, new FakePlatforms(Make.Steam), _store, _files, _settings, _clock);

        await Task.WhenAll(service.FillMissing(default), service.FillMissing(default));

        Assert.Equal([Direct], _store.Calls);
    }
}
