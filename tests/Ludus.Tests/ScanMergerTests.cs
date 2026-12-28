using Ludus.Domain;

namespace Ludus.Tests;

public class ScanMergerTests
{
    private const string J = @"J:\SteamLibrary", X = @"X:\SteamLibrary";
    private static readonly LibraryFolder[] Folders = [Make.Folder(1, J), Make.Folder(2, X)];

    private static ScannedGame Found(long id, string name, DateTime? played = null) =>
        new(id.ToString(), name, $"steam://rungameid/{id}", played);

    private static ScannedLibrary Library(string path, params ScannedGame[] games) => new(path, true, games);

    private static (IReadOnlyList<Game> Added, IReadOnlyList<Game> Updated) Merge(Game[] current, params ScannedLibrary[] libraries) =>
        ScanMerger.Merge(current, Folders, new ScanOutput([J, X], libraries), Make.Steam.Id);

    [Fact]
    public void A_new_game_is_added_with_its_folder()
    {
        var (added, updated) = Merge([], Library(J), Library(X + @"\", Found(10, "Ten", new DateTime(2026, 1, 1))));
        var game = Assert.Single(added);
        Assert.Equal(new Game(0, 1, 2, "10", "Ten", false, "steam://rungameid/10", null, null, false, null,
            new DateTime(2026, 1, 1), true, false, false, false, true, false, null), game);
        Assert.Empty(updated);
    }

    private static IReadOnlyList<Game> AddedByXbox(Game current)
    {
        LibraryFolder folder = new(3, Make.Xbox.Id, @"J:\XboxGames", true, true);
        ScannedGame game = new("Some_1", "Some: Game", @"shell:AppsFolder\Some_1!Game", null) { FolderName = "Some- Game" };
        return ScanMerger.Merge([current], [folder], new ScanOutput([folder.Path], [Library(folder.Path, game)]), Make.Xbox.Id).Added;
    }

    [Fact]
    public void A_game_added_by_hand_is_not_repeated_by_its_store()
    {
        Assert.Empty(AddedByXbox(Make.ManualGame(1, "x", nsfw: true) with { LaunchTarget = @"J:\XboxGames\Some- Game\Content\game.exe" }));
        Assert.Single(AddedByXbox(Make.ManualGame(1, "x") with { LaunchTarget = @"J:\XboxGames\Some- Game 2\Content\game.exe" }));
    }

    [Fact]
    public void A_manual_game_in_the_steam_install_directory_stays_the_only_row()
    {
        var mine = Make.ManualGame(5, "Mine", nsfw: true) with { LaunchTarget = J + @"\steamapps\common\Game Files\bin\game.exe" };
        var found = Found(10, "Display Name") with { FolderName = "Game Files" };
        var (added, updated) = Merge([mine], Library(J, found));
        Assert.Empty(added);
        Assert.Empty(updated);

        var outside = mine with { LaunchTarget = J + @"\Game Files\game.exe" };
        Assert.Equal("Game Files", Assert.Single(Merge([outside], Library(J, found)).Added).FolderName);
    }

    [Fact]
    public void A_scan_fills_an_existing_steam_rows_install_directory_and_keeps_its_data()
    {
        var old = Make.SteamGame(10, "Custom", hidden: true, nsfw: true) with { IsNameCustom = true, PlaySeconds = 123 };
        var found = Found(10, "Display Name") with { FolderName = "Game Files" };

        var (added, updated) = Merge([old], Library(J, found));

        Assert.Empty(added);
        Assert.Equal(old with { FolderName = "Game Files" }, Assert.Single(updated));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_mark_of_a_plain_game_passes_to_the_one_of_its_store(bool isNsfw)
    {
        var plain = Make.FolderGame(1, "Some- Game", @"J:\XboxGames\Some- Game\Content\game.exe") with { IsNsfw = isNsfw };
        var added = Assert.Single(AddedByXbox(plain));
        Assert.Equal((isNsfw, isNsfw), (added.IsNsfw, added.IsNsfwDecided));
    }

    [Fact]
    public void The_newer_last_played_date_is_kept()
    {
        DateTime old = new(2025, 1, 1), recent = new(2026, 1, 1);
        Game[] current = [Make.SteamGame(1, "A", played: recent), Make.SteamGame(2, "B", played: old), Make.SteamGame(3, "C", played: old)];
        var updated = Merge(current, Library(J, Found(1, "A", old), Found(2, "B", recent), Found(3, "C")), Library(X)).Updated;
        Assert.Equal(recent, Assert.Single(updated).LastPlayed);
    }

    [Fact]
    public void The_hours_are_the_ones_of_the_store_and_stay_when_it_says_nothing()
    {
        Game[] current = [Make.SteamGame(1, "A") with { PlaySeconds = 100 }, Make.SteamGame(2, "B") with { PlaySeconds = 100 }];
        var (added, updated) = Merge(current,
            Library(J, Found(1, "A") with { PlaySeconds = 60 }, Found(2, "B"), Found(3, "C") with { PlaySeconds = 120 }, Found(4, "D")), Library(X));
        Assert.Equal((1L, 60L), (Assert.Single(updated).Id, updated[0].PlaySeconds));
        Assert.Equal([120L, 0L], added.Select(g => g.PlaySeconds));
    }

    [Fact]
    public void A_name_edited_by_the_user_survives_and_others_follow_the_store()
    {
        Game[] current = [Make.SteamGame(1, "Mine") with { IsNameCustom = true }, Make.SteamGame(2, "Before")];
        var updated = Merge(current, Library(J, Found(1, "Store"), Found(2, "After")), Library(X)).Updated;
        Assert.Equal("After", Assert.Single(updated).Name);
    }

    [Fact]
    public void Marks_and_cover_survive_uninstall_and_reinstall()
    {
        var marked = Make.SteamGame(1, "A", hidden: true, nsfw: true) with { CoverFile = "1.jpg", IsNsfwDecided = true };
        var gone = Assert.Single(Merge([marked], Library(J), Library(X)).Updated);
        Assert.Equal(marked with { IsInstalled = false }, gone);
        Assert.Equal(marked, Assert.Single(Merge([gone], Library(J, Found(1, "A")), Library(X)).Updated));
    }

    [Fact]
    public void An_unplugged_drive_changes_nothing()
    {
        var (added, updated) = Merge([Make.SteamGame(1, "A")], new ScannedLibrary(J, false, []), Library(X));
        Assert.Empty(added);
        Assert.Empty(updated);
    }

    [Fact]
    public void A_game_that_moved_to_another_drive_stays_one_row()
    {
        var (added, updated) = Merge([Make.SteamGame(1, "A")], Library(J), Library(X, Found(1, "A")));
        Assert.Empty(added);
        Assert.Equal(2, Assert.Single(updated).LibraryFolderId);
    }

    [Fact]
    public void Games_of_a_folder_no_longer_known_become_uninstalled()
    {
        var game = Make.SteamGame(1, "A") with { LibraryFolderId = null };
        Assert.False(Assert.Single(Merge([game], Library(J), Library(X)).Updated).IsInstalled);
    }

    [Fact]
    public void Nothing_changes_when_the_list_of_folders_could_not_be_read()
    {
        var game = Make.SteamGame(1, "A") with { LibraryFolderId = null };
        Assert.Empty(ScanMerger.Merge([game, Make.SteamGame(2, "B")], Folders, new ScanOutput(null, []), 1).Updated);
    }

    [Fact]
    public void Games_of_a_disabled_folder_are_not_touched()
    {
        LibraryFolder[] folders = [Make.Folder(1, J, enabled: false), Make.Folder(2, X)];
        Assert.Empty(ScanMerger.Merge([Make.SteamGame(1, "A")], folders, new ScanOutput([J, X], [Library(X)]), 1).Updated);
    }

    [Fact]
    public void A_program_chosen_by_the_user_survives_and_others_follow_the_scan()
    {
        LibraryFolder[] folders = [new(1, Make.None.Id, @"J:\Games", true, false)];
        Game[] current =
        [
            Make.FolderGame(1, "A", @"J:\Games\A\mine.exe") with { IsTargetCustom = true }, Make.FolderGame(2, "B", @"J:\Games\B\old.exe")
        ];
        ScannedLibrary library = Library(@"J:\Games",
            new ScannedGame("a", "A", @"J:\Games\A\a.exe", null), new ScannedGame("b", "B", @"J:\Games\B\new.exe", null));

        var updated = ScanMerger.Merge(current, folders, new ScanOutput([], [library]), Make.None.Id).Updated;

        Assert.Equal(current[1] with { LaunchTarget = @"J:\Games\B\new.exe" }, Assert.Single(updated));
    }

    [Fact]
    public void A_folder_game_that_comes_back_keeps_everything_the_user_set()
    {
        LibraryFolder[] folders = [new(1, Make.None.Id, @"J:\Games", true, false)];
        var mine = Make.FolderGame(1, "A", @"J:\Games\A\mine.exe") with
        {
            Name = "Mine", IsNameCustom = true, IsTargetCustom = true, LaunchArguments = "-w", IsHidden = true, IsNsfw = true, IsNsfwDecided = true
        };
        var gone = Assert.Single(ScanMerger.Merge([mine], folders, new ScanOutput([], [Library(@"J:\Games")]), Make.None.Id).Updated);
        Assert.Equal(mine with { IsInstalled = false }, gone);

        ScannedGame found = new("a", "A", @"J:\Games\A\a.exe", null);
        Assert.Equal(mine, Assert.Single(ScanMerger.Merge([gone], folders, new ScanOutput([], [Library(@"J:\Games", found)]), Make.None.Id).Updated));
    }

    [Fact]
    public void A_scan_that_kept_the_program_changes_neither_it_nor_when_it_was_searched()
    {
        LibraryFolder[] folders = [new(1, Make.None.Id, @"J:\Games", true, false)];
        var emptied = Make.FolderGame(1, "A", "");
        ScannedLibrary library = Library(@"J:\Games", new ScannedGame("a", "A", null, null));
        Assert.Empty(ScanMerger.Merge([emptied], folders, new ScanOutput([], [library]), Make.None.Id).Updated);
    }

    [Fact]
    public void A_search_saves_when_it_was_done()
    {
        LibraryFolder[] folders = [new(1, Make.None.Id, @"J:\Games", true, false)];
        DateTime searched = new(2026, 12, 26);
        ScannedLibrary library = Library(@"J:\Games",
            new ScannedGame("a", "A", "a.exe", null, searched), new ScannedGame("b", "B", "b.exe", null, searched));
        var (added, updated) = ScanMerger.Merge([Make.FolderGame(1, "A", "a.exe")], folders, new ScanOutput([], [library]), Make.None.Id);
        Assert.Equal(searched, Assert.Single(added).ProgramSearchedAt);
        Assert.Equal(searched, Assert.Single(updated).ProgramSearchedAt);
    }

    [Theory]
    [InlineData(@"j:\games\SUNNYCAFE\SunnyCafe.exe", true)]
    [InlineData(@"J:\Games\SunnyCafe 2\SunnyCafe.exe", false)]
    public void A_game_found_in_the_folder_of_a_nsfw_one_added_by_hand_is_nsfw_too(string byHand, bool isNsfw)
    {
        LibraryFolder[] folders = [new(1, Make.None.Id, @"J:\Games", true, false)];
        ScannedLibrary library = Library(@"J:\Games", new ScannedGame("sunnycafe", "SunnyCafe", @"J:\Games\SunnyCafe\InitSetting.exe", null));
        var mine = Make.ManualGame(5, "Mine", nsfw: true) with { LaunchTarget = byHand };

        var game = Assert.Single(ScanMerger.Merge([mine], folders, new ScanOutput([], [library]), Make.None.Id).Added);

        Assert.Equal((isNsfw, isNsfw), (game.IsNsfw, game.IsNsfwDecided));
    }

    [Fact]
    public void A_game_already_added_by_hand_is_not_repeated()
    {
        LibraryFolder[] folders = [new(1, Make.None.Id, @"J:\Games", true, false)];
        ScannedLibrary library = Library(@"J:\Games",
            new ScannedGame("stray", "Stray", @"j:\games\STRAY\game.exe", null), new ScannedGame("other", "Other", @"J:\Games\Other\o.exe", null));

        var added = ScanMerger.Merge([Make.ManualGame(5, "Stray")], folders, new ScanOutput([], [library]), Make.None.Id).Added;

        Assert.Equal("Other", Assert.Single(added).Name);
    }

    [Fact]
    public void Games_added_by_hand_and_unchanged_games_are_not_updated()
    {
        var byHand = Make.ManualGame(5, "Mine") with { PlatformId = 1 };
        var (added, updated) = Merge([byHand, Make.SteamGame(1, "A")], Library(J, Found(1, "A")), Library(X));
        Assert.Empty(added);
        Assert.Empty(updated);
    }
}
