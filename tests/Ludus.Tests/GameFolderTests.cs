using Ludus.Domain;

namespace Ludus.Tests;

public class GameFolderTests
{
    private const string Folder = @"J:\Ubisoft Games\Black Flag";

    [Theory]
    [InlineData(@"J:\Ubisoft Games\Black Flag\play.exe", true)]
    [InlineData(@"j:\ubisoft games\black flag\bin\x64\play.exe", true)]
    [InlineData(@"J:\Ubisoft Games\Black Flag\bin\Support\play.exe", true)]
    [InlineData(@"J:\Ubisoft Games\Black Flag\Supporters\play.exe", true)]
    [InlineData(@"J:\Ubisoft Games\Black Flag 2\play.exe", false)]
    [InlineData(@"J:\Ubisoft Games\Black Flag\Support\Common\DXSETUP.exe", false)]
    [InlineData(@"J:\Ubisoft Games\Black Flag\support\vcredist_x64_2012.exe", false)]
    [InlineData(@"J:\Ubisoft Games\Black Flag\__Installer\Touchup.exe", false)]
    public void The_installers_that_a_store_runs_from_the_folder_are_not_the_game(string program, bool isGame) =>
        Assert.Equal(isGame, GameFolder.IsProgramOf(Folder, program));

    private static readonly Platform[] Platforms = [Make.Steam, Make.None, Make.Xbox, Make.Ea, Make.Ubisoft];

    private static readonly LibraryFolder[] Libraries =
    [
        Make.Folder(1, @"J:\SteamLibrary"), new(2, Make.None.Id, @"J:\Copied\", true, false),
        new(3, Make.Xbox.Id, @"J:\XboxGames", true, true), new(4, Make.Ea.Id, @"J:\EA", true, true)
    ];

    private static string? Of(Game game) => GameFolders.Of(game, Libraries, Platforms) is { Count: > 0 } folders ? string.Join("|", folders) : null;

    private static Game StoreGame(Platform platform, long folder, string id, string folderName) =>
        Make.SteamGame(1, "Some", folder) with { PlatformId = platform.Id, ExternalId = id, FolderName = folderName, LaunchTarget = "store://" + id };

    [Theory]
    [InlineData("game.exe")]
    [InlineData(@"bin\game.exe")]
    public void A_manual_shortcut_cannot_expose_a_private_store_game(string relativeProgram)
    {
        const string folder = @"J:\SteamLibrary\steamapps\common\Mine";
        var store = Make.SteamGame(1, "Private", nsfw: true);
        var manual = Make.ManualGame(2, "Other") with { LaunchTarget = Path.Combine(folder, relativeProgram) };
        var places = new[] { (store, folder), (manual, Path.GetDirectoryName(manual.LaunchTarget)!) };
        Assert.Empty(GameFolders.RunningForSession(places, [manual.LaunchTarget]));
        Assert.Contains(manual.Id, GameFolders.Running(places, [manual.LaunchTarget]));
    }

    [Fact]
    public void Two_entries_for_the_same_store_game_do_not_publish_either_alias()
    {
        const string folder = @"J:\SteamLibrary\steamapps\common\Mine";
        var store = Make.SteamGame(1, "Store") with { IsNsfwDecided = true };
        var manual = Make.ManualGame(2, "Other") with { LaunchTarget = Path.Combine(folder, "bin", "game.exe") };
        var places = new[] { (store, folder), (manual, Path.GetDirectoryName(manual.LaunchTarget)!) };
        Assert.Empty(GameFolders.RunningForSession(places, [manual.LaunchTarget]));
    }

    [Fact]
    public void Each_kind_of_game_has_its_folder()
    {
        Assert.Equal(@"J:\EA\FC 26", Of(StoreGame(Make.Ea, 4, "x", "FC 26")));
        // Windows may name the package or the folder where its files are.
        Assert.Equal(@"shell:AppsFolder\Some_1|J:\XboxGames\Some", Of(StoreGame(Make.Xbox, 3, "Some_1", "Some")));
        Assert.Equal(@"J:\Copied\sifu", Of(Make.FolderGame(1, "Sifu", @"J:\Copied\Sifu\bin\x64\sifu.exe", folder: 2)));
        Assert.Equal(@"J:\Games\Mine", Of(Make.ManualGame(1, "Mine")));
        // Opened with another program that the user chose, it is still in its folder.
        Assert.Equal(@"J:\EA\FC 26", Of(StoreGame(Make.Ea, 4, "x", "FC 26") with { LaunchTarget = @"C:\Tools\mod.exe", IsTargetCustom = true }));
    }

    [Theory]
    [InlineData(@"C:\game.exe")]
    [InlineData("steam://rungameid/10")]
    [InlineData("")]
    [InlineData(@"C:\Users\me\Desktop\Game.lnk")]
    [InlineData(@"C:\Users\me\Desktop\Game.URL")]
    public void A_target_that_does_not_say_where_the_game_is_gives_no_folder(string target) =>
        Assert.Null(Of(Make.ManualGame(1, "Mine") with { LaunchTarget = target }));

    [Theory]
    [InlineData(@"C:\Program Files (x86)\Steam\steam.exe")]
    [InlineData(@"C:\Program Files (x86)\Battle.net\Battle.net.exe")]
    [InlineData(@"D:\Epic\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe")]
    public void A_store_that_opens_the_game_is_not_the_game(string target) => Assert.Null(Of(Make.ManualGame(1, "Mine") with { LaunchTarget = target }));

    [Fact]
    public void A_program_of_Windows_is_not_a_game()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        Assert.Null(Of(Make.ManualGame(1, "Mine") with { LaunchTarget = windows + @"\explorer.exe" }));
        Assert.Null(Of(Make.ManualGame(1, "Mine") with { LaunchTarget = windows + @"\System32\cmd.exe" }));
    }

    [Fact]
    public void In_a_folder_with_other_things_only_the_program_itself_is_the_game()
    {
        string[] shared =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\Downloads", @"J:\Copied", @"J:\EA"
        ];
        foreach (var folder in shared)
        {
            var target = folder + @"\game.exe";
            Assert.Equal(target, Of(Make.ManualGame(1, "Mine") with { LaunchTarget = target }));
        }

        Game game = Make.ManualGame(1, "Mine");
        Assert.Equal([1L], GameFolders.Running([(game, @"J:\Copied\game.exe")], [@"j:\copied\GAME.exe"]));
        Assert.Empty(GameFolders.Running([(game, @"J:\Copied\game.exe")], [@"J:\Copied\other.exe", @"J:\Copied\Sub\game.exe"]));
    }

    [Fact]
    public void Of_two_games_in_one_folder_the_one_that_opens_that_program_counts()
    {
        Game one = Make.ManualGame(1, "One") with { LaunchTarget = @"J:\Two\one.exe" }, other = Make.ManualGame(2, "Other") with { LaunchTarget = @"J:\Two\other.exe" };
        (Game, string)[] places = [(one, @"J:\Two"), (other, @"J:\Two")];
        Assert.Equal([2L], GameFolders.Running(places, [@"J:\Two\Other.exe"]));
        // Nothing tells them apart.
        Assert.Equal([1L, 2L], GameFolders.Running(places, [@"J:\Two\bin\engine.exe"]).Order());
        Assert.Equal([1L], GameFolders.Running(places, [@"J:\Two\one.exe", @"J:\Two\bin\engine.exe"]));
    }

    [Fact]
    public void A_shared_folder_can_identify_two_sessions_if_their_running_programs_are_distinct()
    {
        const string folder = @"J:\Two";
        var one = Make.ManualGame(1, "One") with { LaunchTarget = folder + @"\one.exe" };
        var two = Make.ManualGame(2, "Two") with { LaunchTarget = folder + @"\two.exe" };
        var duplicate = Make.ManualGame(3, "Duplicate", nsfw: true) with { LaunchTarget = one.LaunchTarget.ToUpperInvariant() };

        Assert.Equal([1L, 2L], GameFolders.RunningForSession([(one, folder), (two, folder)],
            [one.LaunchTarget, two.LaunchTarget]).Order());
        Assert.Equal([2L], GameFolders.RunningForSession([(one, folder), (two, folder), (duplicate, folder)],
            [one.LaunchTarget, two.LaunchTarget]));
    }

    [Fact]
    public void Steam_counts_its_own_games_and_one_whose_library_is_gone_has_no_folder()
    {
        Assert.Null(Of(Make.SteamGame(1, "A") with { LaunchTarget = @"J:\SteamLibrary\steamapps\common\A\a.exe", IsTargetCustom = true }));
        Assert.Null(Of(StoreGame(Make.Ea, 99, "x", "FC 26")));
    }

    [Fact]
    public void A_steam_session_requires_an_install_directory_and_an_enabled_library()
    {
        var steam = Make.SteamGame(1, "Display Name");
        Assert.Empty(GameFolders.ForSession(steam, Libraries, Platforms));

        steam = steam with { FolderName = "Game Files" };
        Assert.Equal([@"J:\SteamLibrary\steamapps\common\Game Files"], GameFolders.ForSession(steam, Libraries, Platforms));
        Assert.Empty(GameFolders.ForSession(steam, [], Platforms));
        Assert.Empty(GameFolders.ForSession(steam, [Libraries[0] with { IsEnabled = false }], Platforms));
        Assert.Empty(GameFolders.ForSession(steam with { FolderName = @"..\Outside" }, Libraries, Platforms));
        Assert.Empty(GameFolders.Of(steam, Libraries, Platforms));
    }

    private static long[] Running(params string[] programs) => [.. GameFolders.Running(
    [
        (Make.ManualGame(1, "One"), @"J:\Copied"), (Make.ManualGame(2, "Two"), @"J:\Copied\Sifu"),
        (Make.ManualGame(3, "Three"), @"shell:AppsFolder\Some_1"), (Make.ManualGame(3, "Three"), @"J:\XboxGames\Some")
    ], programs).Order()];

    [Fact]
    public void A_program_is_of_the_game_with_the_deepest_folder()
    {
        Assert.Equal([2L], Running(@"j:\copied\sifu\bin\sifu.exe", @"J:\Copied\Sifu\launcher.exe"));
        Assert.Equal([1L], Running(@"J:\Copied\Other\a.exe"));
        Assert.Equal([3L], Running(@"J:\XboxGames\Some\Content\game.exe"));
        Assert.Equal([3L], Running(@"C:\Program Files\WindowsApps\Some_2.0.1.0_x64__1\game.exe"));
        Assert.Empty(Running(@"J:\Copied\Sifu\__Installer\setup.exe", @"C:\Windows\explorer.exe", @"C:\Program Files\WindowsApps\Another_2.0_x64__1\a.exe"));
    }
}
