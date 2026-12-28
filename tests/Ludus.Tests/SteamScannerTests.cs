using System.IO;
using Ludus.Data.Steam;
using Ludus.Domain;

namespace Ludus.Tests;

public sealed class SteamScannerTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private string Steam => _temp.Path("Steam");

    private ScanOutput Scan(params LibraryFolder[] known) => new SteamScanner(() => Steam).Scan(known, []);

    private void Libraries(params string[] paths)
    {
        var entries = paths.Select((p, i) => $"\t\"{i}\"\n\t{{\n\t\t\"path\"\t\t\"{p.Replace(@"\", @"\\")}\"\n\t}}\n");
        _temp.Write(@"Steam\steamapps\libraryfolders.vdf", "\"libraryfolders\"\n{\n" + string.Concat(entries) + "}\n");
    }

    private void Manifest(string library, string id, string name, int flags = 4, long played = 0, string? directory = null)
    {
        var install = directory is null ? "" : $"\t\"installdir\"\t\t\"{directory.Replace(@"\", @"\\")}\"\n";
        _temp.Write($@"{library}\steamapps\appmanifest_{id}.acf", $$"""
            "AppState"
            {
            	"appid"		"{{id}}"
            	"name"		"{{name}}"
            	"StateFlags"		"{{flags}}"
            	"LastPlayed"		"{{played}}"
            {{install}}}
            """);
    }

    private static IEnumerable<string> Names(ScanOutput scan) =>
        scan.Libraries.SelectMany(l => l.Games).Select(g => g.Name).Order();

    [Fact]
    public void Every_library_gives_its_games()
    {
        Libraries(Steam, _temp.Path("J"), _temp.Path("X"));
        Manifest("Steam", "1174180", "Red Dead Redemption 2");
        Manifest("J", "292030", "The Witcher 3: Wild Hunt");
        Manifest("X", "1091500", "Cyberpunk 2077");

        var scan = Scan();

        Assert.Equal([Steam, _temp.Path("J"), _temp.Path("X")], scan.DetectedFolders);
        Assert.Equal(["Cyberpunk 2077", "Red Dead Redemption 2", "The Witcher 3: Wild Hunt"], Names(scan));
        Assert.All(scan.Libraries, l => Assert.True(l.WasRead));
    }

    [Fact]
    public void A_game_carries_its_id_target_and_last_played_in_local_time()
    {
        Libraries(Steam);
        Manifest("Steam", "292030", "The Witcher 3", played: 1_700_000_000);

        var game = Assert.Single(Scan().Libraries[0].Games);

        var played = DateTimeOffset.FromUnixTimeSeconds(1_700_000_000).LocalDateTime;
        Assert.Equal(new ScannedGame("292030", "The Witcher 3", "steam://rungameid/292030", played), game);
    }

    [Fact]
    public void Never_played_gives_no_date()
    {
        Libraries(Steam);
        Manifest("Steam", "292030", "The Witcher 3");

        Assert.Null(Assert.Single(Scan().Libraries[0].Games).LastPlayed);
    }

    [Theory]
    [InlineData("Game Files", "Game Files")]
    [InlineData("Publisher/Game Files", @"Publisher\Game Files")]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData(".", null)]
    [InlineData(@"..\Outside", null)]
    [InlineData(@"Game\..\Another", null)]
    [InlineData(@"C:\Outside", null)]
    [InlineData(@"C:Outside", null)]
    [InlineData(@"\\server\Outside", null)]
    [InlineData(@"\Outside", null)]
    [InlineData("Game:Stream", null)]
    [InlineData("Game. ", null)]
    public void Only_a_relative_install_directory_is_kept_and_the_game_stays_listed(string? directory, string? expected)
    {
        Libraries(Steam);
        Manifest("Steam", "10", "Display Name", directory: directory);

        var game = Assert.Single(Scan().Libraries[0].Games);
        Assert.Equal("Display Name", game.Name);
        Assert.Equal(expected, game.FolderName);
    }

    [Fact]
    public void Redistributables_and_games_not_installed_are_skipped()
    {
        Libraries(Steam);
        Manifest("Steam", "228980", "Steamworks Common Redistributables");
        Manifest("Steam", "10", "Update pending", flags: 6);
        Manifest("Steam", "20", "Downloading", flags: 2);

        Assert.Equal(["Update pending"], Names(Scan()));
    }

    [Theory]
    [InlineData(FileShare.ReadWrite, true)]
    [InlineData(FileShare.None, false)]
    public void A_manifest_in_use_by_steam_never_makes_its_game_look_uninstalled(FileShare share, bool isRead)
    {
        Libraries(Steam);
        Manifest("Steam", "10", "Ten");
        using var inUse = new FileStream(_temp.Path("Steam", "steamapps", "appmanifest_10.acf"), FileMode.Open, FileAccess.ReadWrite, share);

        var library = Assert.Single(Scan().Libraries);
        Assert.Equal(isRead, library.WasRead);
        Assert.Equal(isRead ? 1 : 0, library.Games.Count);
    }

    [Fact]
    public void A_broken_manifest_skips_only_that_game()
    {
        Libraries(Steam);
        Manifest("Steam", "292030", "The Witcher 3");
        _temp.Write(@"Steam\steamapps\appmanifest_1.acf", "\"AppState\"\n{\n\t\"appid\"\t\t\"1\"\n");
        _temp.Write(@"Steam\steamapps\appmanifest_2.acf", "garbage");

        Assert.Equal(["The Witcher 3"], Names(Scan()));
    }

    [Fact]
    public void A_missing_drive_is_reported_as_not_read()
    {
        Libraries(Steam, _temp.Path("gone"));
        Manifest("Steam", "292030", "The Witcher 3");

        var scan = Scan();

        Assert.False(scan.Libraries.Single(l => l.Path == _temp.Path("gone")).WasRead);
        Assert.Equal(2, scan.DetectedFolders!.Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Without_steam_nothing_is_known(string? path)
    {
        var scan = new SteamScanner(() => path).Scan([Make.Folder(1, _temp.Path("J"), detected: false)], []);

        Assert.Null(scan.DetectedFolders);
        Assert.Empty(scan.Libraries);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("\"libraryfolders\"\n{\n}\n")]
    [InlineData("\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Steam\"\n\t}\n\t\"1\"\n\t{\n")]
    public void An_unreadable_list_of_libraries_detects_nothing(string? vdf)
    {
        if (vdf is not null) _temp.Write(@"Steam\steamapps\libraryfolders.vdf", vdf);
        Manifest("Steam", "292030", "The Witcher 3");

        var scan = Scan(Make.Folder(1, Steam));

        Assert.Null(scan.DetectedFolders);
        Assert.Empty(scan.Libraries);
    }

    [Fact]
    public void A_folder_added_by_hand_is_read_too()
    {
        Libraries(Steam);
        Manifest("Mine", "292030", "The Witcher 3");

        var scan = Scan(Make.Folder(2, _temp.Path("Mine"), detected: false));

        Assert.Equal(["The Witcher 3"], Names(scan));
        Assert.Equal([Steam], scan.DetectedFolders);
    }

    [Fact]
    public void A_disabled_folder_is_not_read_but_stays_detected()
    {
        Libraries(Steam, _temp.Path("J"));
        Manifest("J", "292030", "The Witcher 3");
        Manifest("Mine", "1091500", "Cyberpunk 2077");

        var scan = Scan(
            Make.Folder(1, _temp.Path("J").ToUpperInvariant() + @"\", enabled: false),
            Make.Folder(2, _temp.Path("Mine"), enabled: false, detected: false));

        Assert.Empty(Names(scan));
        Assert.Equal([Steam], scan.Libraries.Select(l => l.Path));
        Assert.Contains(_temp.Path("J"), scan.DetectedFolders!);
    }
}
