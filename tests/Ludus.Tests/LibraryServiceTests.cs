using Ludus.Domain;

namespace Ludus.Tests;

public class LibraryServiceTests
{
    private sealed class FakeScanner : IGameScanner
    {
        public string PlatformCode { get; set; } = "steam";
        public ScanOutput Output { get; set; } = new([], []);
        public int Calls { get; private set; }
        public IReadOnlyList<LibraryFolder> Known { get; private set; } = [];
        public IReadOnlyList<Game> KnownGames { get; private set; } = [];
        public Action? DuringScan { get; set; }

        public ScanOutput Scan(IReadOnlyList<LibraryFolder> known, IReadOnlyList<Game> games)
        {
            Calls++;
            (Known, KnownGames) = (known, games);
            DuringScan?.Invoke();
            return Output;
        }
    }

    private readonly FakeScanner _scanner = new();
    private readonly FakePlatforms _platforms = new(Make.Steam, Make.None, Make.Ea, Make.Ubisoft);
    private readonly FakeSettings _settings = new();
    private FakeGames _games = new();
    private FakeFolders? _folders;

    private FakeFolders Folders(params LibraryFolder[] seed) => _folders ??= new FakeFolders(_games, seed);

    private bool Refresh() => new LibraryService([_scanner], _platforms, Folders(), _games, _settings).Refresh();

    private static ScanOutput Output(string[]? detected, params ScannedLibrary[] libraries) => new(detected, libraries);

    private static ScannedLibrary Library(string path, params ScannedGame[] games) => new(path, true, games);

    private static ScannedGame Scanned(string id, string name, DateTime? played = null) =>
        new(id, name, $"steam://rungameid/{id}", played);

    [Fact]
    public void Detected_folders_and_games_are_added()
    {
        _scanner.Output = Output([@"C:\Steam"], Library(@"C:\Steam", Scanned("10", "Ten")));

        Assert.True(Refresh());

        var folder = Assert.Single(Folders().List());
        Assert.Equal(new LibraryFolder(folder.Id, Make.Steam.Id, @"C:\Steam", true, true), folder);
        var game = Assert.Single(_games.List());
        Assert.Equal((folder.Id, "Ten"), (game.LibraryFolderId, game.Name));
    }

    [Fact]
    public void The_name_of_the_folder_is_kept_and_follows_the_scan()
    {
        _scanner.Output = Output([@"C:\Steam"], Library(@"C:\Steam", Scanned("10", "Ten") with { FolderName = "ten" }));
        Refresh();
        Assert.Equal("ten", Assert.Single(_games.List()).FolderName);

        _scanner.Output = Output([@"C:\Steam"], Library(@"C:\Steam", Scanned("10", "Ten") with { FolderName = "Ten- Two" }));
        Assert.True(Refresh());
        Assert.Equal("Ten- Two", Assert.Single(_games.List()).FolderName);
    }

    [Fact]
    public void A_folder_written_differently_is_not_added_again()
    {
        Folders(Make.Folder(1, @"C:\Steam"));
        _scanner.Output = Output([@"c:\STEAM\"]);

        Assert.False(Refresh());

        Assert.Single(Folders().List());
    }

    [Fact]
    public void A_folder_no_longer_detected_is_deleted_and_one_added_by_hand_stays()
    {
        Folders(Make.Folder(1, @"J:\Old"), Make.Folder(2, @"X:\Mine", detected: false));
        _scanner.Output = Output([]);

        Assert.True(Refresh());

        Assert.Equal([@"X:\Mine"], Folders().List().Select(f => f.Path));
    }

    [Fact]
    public void Without_the_list_of_the_store_nothing_is_deleted_or_uninstalled()
    {
        _games = new FakeGames(Make.SteamGame(10, "Ten"));
        Folders(Make.Folder(1, @"J:\Old"));
        _scanner.Output = Output(null);

        Assert.False(Refresh());

        Assert.Single(Folders().List());
        Assert.True(_games.Get(10)!.IsInstalled);
    }

    [Fact]
    public void The_games_of_a_deleted_folder_are_no_longer_installed()
    {
        _games = new FakeGames(Make.SteamGame(10, "Ten"));
        Folders(Make.Folder(1, @"J:\Old"));
        _scanner.Output = Output([]);

        Refresh();

        Assert.False(_games.Get(10)!.IsInstalled);
    }

    [Fact]
    public void A_folder_added_by_hand_that_the_store_lists_becomes_detected_and_stays_disabled()
    {
        Folders(Make.Folder(1, @"J:\Lib", enabled: false, detected: false));
        _scanner.Output = Output([@"J:\Lib"]);

        Assert.True(Refresh());

        Assert.Equal(Make.Folder(1, @"J:\Lib", enabled: false), Assert.Single(Folders().List()));
    }

    [Fact]
    public void A_plain_folder_that_the_store_starts_to_list_becomes_a_library()
    {
        _games = new FakeGames(Make.FolderGame(1, "A", @"J:\Lib\A\a.exe"));
        Folders(new LibraryFolder(1, Make.None.Id, @"J:\Lib", true, false));
        _scanner.Output = Output([@"j:\lib"]);

        Assert.True(Refresh());

        Assert.True(Assert.Single(Folders().List()) is { IsDetected: true, IsEnabled: true, PlatformId: 1 });
        Assert.Null(_games.Get(1)!.LibraryFolderId);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void A_folder_added_by_hand_never_passes_to_a_store(bool wasRead, bool hasGame)
    {
        _scanner.PlatformCode = "ubisoft";
        _games = new FakeGames(Make.FolderGame(1, "Hades", @"J:\Games\Hades\hades.exe"), Make.FolderGame(2, "Unity", @"J:\Games\Unity\acu.exe"));
        LibraryFolder plain = new(1, Make.None.Id, @"J:\Games", true, false);
        Folders(plain);
        ScannedGame[] found = hasGame ? [Scanned("720", "Unity") with { FolderName = "Unity" }] : [];
        _scanner.Output = Output([@"j:\games\", @"J:\Store"], new ScannedLibrary(@"J:\Games", wasRead, found),
            Library(@"J:\Store", Scanned("273", "AC IV") with { FolderName = "AC IV" }));

        Assert.True(Refresh());

        Assert.Equal([plain], Folders().List().Where(f => f.Path == @"J:\Games"));
        Assert.All(_games.List().Take(2), g => Assert.Equal(1, g.LibraryFolderId));
        Assert.Equal(["AC IV", "Hades", "Unity"], _games.List().Select(g => g.Name).Order());
        Assert.False(Refresh());
    }

    [Fact]
    public void Two_stores_may_share_a_folder()
    {
        _scanner.PlatformCode = "ubisoft";
        LibraryFolder ea = new(1, Make.Ea.Id, @"D:\Shared", true, true);
        _games = new FakeGames(Make.SteamGame(1, "FC") with { PlatformId = Make.Ea.Id });
        Folders(ea);
        _scanner.Output = Output([@"D:\Shared"], Library(@"D:\Shared", Scanned("273", "AC IV") with { FolderName = "AC IV" }));

        Assert.True(Refresh());

        Assert.Equal([ea], Folders().List());
        Assert.Equal([("FC", true), ("AC IV", true)], _games.List().Select(g => (g.Name, g.IsInstalled)));
        Assert.False(Refresh());
    }

    [Fact]
    public void The_scanner_gets_only_the_folders_of_its_platform()
    {
        Folders(Make.Folder(1, @"J:\Lib"), new LibraryFolder(2, Make.None.Id, @"J:\Other", true, false));

        Refresh();

        Assert.Equal([Make.Folder(1, @"J:\Lib")], _scanner.Known);
    }

    [Fact]
    public void The_scanner_gets_only_the_detected_games_of_its_platform()
    {
        _games = new FakeGames(Make.SteamGame(1, "A"), Make.ManualGame(2, "B"), Make.ManualGame(3, "C") with { PlatformId = Make.Steam.Id });

        Refresh();

        Assert.Equal(["A"], _scanner.KnownGames.Select(g => g.Name));
    }

    [Fact]
    public void A_disabled_platform_is_not_scanned()
    {
        _platforms.Update(Make.Steam with { IsEnabled = false });

        Assert.False(Refresh());

        Assert.Equal(0, _scanner.Calls);
    }

    [Fact]
    public void With_marking_off_no_game_is_left_waiting_for_its_mark()
    {
        _settings.Save(FakeSettings.Seed with { MarkAdult = false });
        _games = new FakeGames(Make.SteamGame(1, "Pending"), Make.SteamGame(2, "Mine", nsfw: true) with { IsNsfwDecided = true });
        Folders(Make.Folder(1, @"C:\Steam"));
        _scanner.Output = Output([@"C:\Steam"], Library(@"C:\Steam", Scanned("1", "Pending"), Scanned("2", "Mine"), Scanned("3", "New")));

        Assert.True(Refresh());

        Assert.Equal([("Pending", false, true), ("Mine", true, true), ("New", false, true)],
            _games.List().Select(g => (g.Name, g.IsNsfw, g.IsNsfwDecided)));
        Assert.False(Refresh());
    }

    [Fact]
    public void With_marking_on_a_new_game_waits_for_its_mark()
    {
        _scanner.Output = Output([@"C:\Steam"], Library(@"C:\Steam", Scanned("3", "New")));
        Refresh();
        Assert.False(Assert.Single(_games.List()).IsNsfwDecided);
    }

    [Fact]
    public void A_second_refresh_without_changes_reports_none()
    {
        _scanner.Output = Output([@"C:\Steam"], Library(@"C:\Steam", Scanned("10", "Ten")));
        Refresh();

        Assert.False(Refresh());

        Assert.Single(_games.List());
    }

    [Fact]
    public void What_the_user_changes_during_the_scan_is_kept()
    {
        var before = Make.SteamGame(10, "Ten");
        _games = new FakeGames(before);
        Folders(Make.Folder(1, @"C:\Steam"));
        _scanner.Output = Output([@"C:\Steam"], Library(@"C:\Steam", Scanned("10", "Store name", new DateTime(2026, 1, 1))));
        var edited = before with
        {
            Name = "Mine", IsNameCustom = true, IsHidden = true, IsNsfw = true, IsNsfwDecided = true,
            CoverFile = "10.jpg", IsCoverCustom = true, StoreAttemptedAt = new DateTime(2026, 2, 2),
            LastPlayed = new DateTime(2026, 3, 3), LaunchTarget = @"C:\mine.exe", IsTargetCustom = true
        };
        // The change lands after the merge has taken its list of games.
        _scanner.DuringScan = () => _games.AfterList = () => _games.Update(edited);

        Refresh();

        Assert.Equal(edited, _games.Get(10));
    }

    [Fact]
    public void A_program_emptied_while_merging_stays_empty_for_the_next_scan()
    {
        var before = Make.SteamGame(10, "Ten");
        _games = new FakeGames(before);
        Folders(Make.Folder(1, @"C:\Steam"));
        _scanner.Output = Output([@"C:\Steam"], Library(@"C:\Steam", new ScannedGame("10", "New name", null, null)));
        _scanner.DuringScan = () => _games.AfterList = () => _games.Update(before with { LaunchTarget = "" });

        Refresh();

        Assert.Equal(("New name", ""), (_games.Get(10)!.Name, _games.Get(10)!.LaunchTarget));
    }

    [Fact]
    public void Time_counted_while_merging_is_kept_and_the_one_of_the_store_replaces_it()
    {
        var before = Make.SteamGame(10, "Ten") with { PlaySeconds = 100 };
        _games = new FakeGames(before);
        Folders(Make.Folder(1, @"C:\Steam"));
        _scanner.Output = Output([@"C:\Steam"], Library(@"C:\Steam", Scanned("10", "New name")));
        _scanner.DuringScan = () => _games.AfterList = () => _games.Update(before with { PlaySeconds = 160 });
        Refresh();
        Assert.Equal(("New name", 160L), (_games.Get(10)!.Name, _games.Get(10)!.PlaySeconds));

        _scanner.DuringScan = null;
        _scanner.Output = Output([@"C:\Steam"], Library(@"C:\Steam", Scanned("10", "New name") with { PlaySeconds = 7200 }));
        Assert.True(Refresh());
        Assert.Equal(7200, _games.Get(10)!.PlaySeconds);
    }

    [Fact]
    public void A_game_deleted_while_merging_is_not_brought_back()
    {
        _games = new FakeGames(Make.SteamGame(10, "Ten"));
        Folders(Make.Folder(1, @"C:\Steam"));
        _scanner.Output = Output([@"C:\Steam"], Library(@"C:\Steam", Scanned("10", "New name")));
        _scanner.DuringScan = () => _games.AfterList = () => _games.Delete(10);

        Assert.False(Refresh());

        Assert.Empty(_games.List());
    }

    [Fact]
    public async Task Overlapping_refreshes_run_one_at_a_time()
    {
        var running = 0;
        var most = 0;
        _scanner.Output = Output([@"C:\Steam"], Library(@"C:\Steam", Scanned("10", "Ten")));
        _scanner.DuringScan = () =>
        {
            most = Math.Max(most, Interlocked.Increment(ref running));
            Thread.Sleep(50);
            Interlocked.Decrement(ref running);
        };
        var service = new LibraryService([_scanner], _platforms, Folders(), _games, _settings);

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(service.Refresh)));

        Assert.Equal(1, most);
        Assert.Single(_games.List());
    }
}
