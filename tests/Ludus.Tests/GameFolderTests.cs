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

    private static string? Of(Game game) => GameFolders.Of(game, Libraries, Platforms);

    private static Game StoreGame(Platform platform, long folder, string id, string folderName) =>
        Make.SteamGame(1, "Some", folder) with { PlatformId = platform.Id, ExternalId = id, FolderName = folderName, LaunchTarget = "store://" + id };

    [Fact]
    public void Each_kind_of_game_has_its_folder()
    {
        Assert.Equal(@"J:\EA\FC 26", Of(StoreGame(Make.Ea, 4, "x", "FC 26")));
        Assert.Equal(@"shell:AppsFolder\Some_1", Of(StoreGame(Make.Xbox, 3, "Some_1", "Some")));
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

    [Fact]
    public void Steam_counts_its_own_games_and_one_whose_library_is_gone_has_no_folder()
    {
        Assert.Null(Of(Make.SteamGame(1, "A") with { LaunchTarget = @"J:\SteamLibrary\steamapps\common\A\a.exe", IsTargetCustom = true }));
        Assert.Null(Of(StoreGame(Make.Ea, 99, "x", "FC 26")));
    }

    private static long[] Running(params string[] programs) => [.. GameFolders.Running(new Dictionary<long, string>
    {
        [1] = @"J:\Copied", [2] = @"J:\Copied\Sifu", [3] = @"shell:AppsFolder\Some_1"
    }, programs).Order()];

    [Fact]
    public void A_program_is_of_the_game_with_the_deepest_folder()
    {
        Assert.Equal([2L], Running(@"j:\copied\sifu\bin\sifu.exe", @"J:\Copied\Sifu\launcher.exe"));
        Assert.Equal([1L], Running(@"J:\Copied\Other\a.exe"));
        Assert.Equal([3L], Running(@"C:\Program Files\WindowsApps\Some_2.0.1.0_x64__1\game.exe"));
        Assert.Empty(Running(@"J:\Copied\Sifu\__Installer\setup.exe", @"C:\Windows\explorer.exe", @"C:\Program Files\WindowsApps\Another_2.0_x64__1\a.exe"));
    }
}
