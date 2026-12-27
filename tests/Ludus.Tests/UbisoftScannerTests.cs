using Ludus.Data;
using Ludus.Data.Folders;
using Ludus.Data.Ubisoft;
using Ludus.Domain;
using Microsoft.Win32;

namespace Ludus.Tests;

public sealed class UbisoftScannerTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private List<UbisoftInstall>? _installs = [];

    public void Dispose() => _temp.Dispose();

    private string J => _temp.Path("J", "Ubisoft Games");

    private static string MissingDrive => Enumerable.Range('A', 26).Select(c => $@"{(char)c}:\").First(d => !Directory.Exists(d));

    private ScanOutput Scan(params LibraryFolder[] known) => new UbisoftScanner(() => _installs).Scan(known, []);

    /// <summary>As Ubisoft Connect writes it: with the other bars and one at the end.</summary>
    private void Register(string library, string folder, int id, string? name = null) =>
        _installs!.Add(new UbisoftInstall(id, Path.Combine(library, folder).Replace('\\', '/') + '/', name));

    private void Install(string library, string folder, int id, string? name = null)
    {
        Register(library, folder, id, name);
        _temp.Write(Path.Combine(library, folder, "uplay_install.manifest"), "x");
    }

    private static LibraryFolder Known(string path, bool enabled = true, bool detected = true) => new(1, Make.Ubisoft.Id, path, enabled, detected);

    private static IEnumerable<string> Names(ScanOutput scan) => scan.Libraries.SelectMany(l => l.Games).Select(g => g.Name).Order();

    [Fact]
    public void A_game_opens_through_ubisoft_connect()
    {
        Install(J, "Tom Clancy's Ghost Recon Wildlands", 1771, "Tom Clancy's Ghost Recon® Wildlands");

        var scan = Scan();

        Assert.Equal([J], scan.DetectedFolders);
        var library = Assert.Single(scan.Libraries);
        Assert.True(library.WasRead);
        Assert.Equal(
            new ScannedGame("1771", "Tom Clancy's Ghost Recon Wildlands", "uplay://launch/1771/0", null) { FolderName = "Tom Clancy's Ghost Recon Wildlands" },
            Assert.Single(library.Games));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ™ ")]
    public void Without_a_name_the_folder_gives_it(string? name)
    {
        Install(J, "Rayman® Legends", 1, name);
        Assert.Equal(["Rayman Legends"], Names(Scan()));
    }

    [Fact]
    public void A_leftover_in_a_plain_folder_does_not_make_it_a_library()
    {
        var plain = _temp.Path("J", "Games");
        Directory.CreateDirectory(plain);
        Register(plain, "Assassin's Creed Unity", 720);

        var scan = Scan();

        Assert.Empty(scan.DetectedFolders!);
        Assert.Empty(scan.Libraries);
    }

    [Fact]
    public void A_leftover_next_to_a_game_is_not_a_game()
    {
        Install(J, "AC IV", 273);
        Register(J, "Gone", 1);
        Directory.CreateDirectory(Path.Combine(J, "Empty"));
        Register(J, "Empty", 2);

        Assert.Equal(["AC IV"], Names(Scan()));
    }

    [Fact]
    public void A_missing_drive_is_detected_and_not_read()
    {
        var gone = Path.Combine(MissingDrive, "Ubisoft Games");
        Register(gone, "AC IV", 273);

        var scan = Scan();

        Assert.Equal([gone], scan.DetectedFolders);
        Assert.False(Assert.Single(scan.Libraries).WasRead);
    }

    [Fact]
    public void Odd_folders_and_the_ones_of_steam_are_left_out()
    {
        foreach (var folder in new[] { "C:/AC IV/", "C:/", "", "AC IV", "a\0b" }) _installs!.Add(new UbisoftInstall(1, folder, "x"));
        Install(_temp.Path("X", "steamapps", "common"), "AC IV", 273);

        Assert.Empty(Scan().DetectedFolders!);
    }

    [Fact]
    public void Without_the_list_nothing_is_known_about_any_folder()
    {
        Directory.CreateDirectory(J);
        _installs = null;

        var scan = Scan(Known(J));

        Assert.Null(scan.DetectedFolders);
        Assert.False(Assert.Single(scan.Libraries).WasRead);
    }

    [Fact]
    public void An_uninstalled_game_leaves_its_folder()
    {
        Install(J, "AC IV", 273);
        _installs!.Clear();

        Assert.Empty(Scan(Known(J)).DetectedFolders!);
    }

    [Fact]
    public void A_disabled_folder_is_detected_and_not_read()
    {
        Install(J, "AC IV", 273);

        var scan = Scan(Known(J, enabled: false));

        Assert.Single(scan.DetectedFolders!);
        Assert.Empty(scan.Libraries);
    }

    [Fact]
    public void A_folder_added_by_hand_is_read()
    {
        Directory.CreateDirectory(J);

        var scan = Scan(Known(J, detected: false));

        Assert.Empty(scan.DetectedFolders!);
        Assert.True(Assert.Single(scan.Libraries).WasRead);
    }

    [Fact]
    public void A_leftover_in_a_plain_folder_whose_drive_goes_away_changes_nothing()
    {
        using var temp = new TempDatabase();
        GameRepository games = new(temp.Database);
        LibraryFolderRepository folders = new(temp.Database);
        PlatformRepository platforms = new(temp.Database);
        var plain = Path.Combine(MissingDrive, "Games");
        var none = platforms.List().Single(p => p.Code == "none").Id;
        var id = folders.Add(new LibraryFolder(0, none, plain, true, false));
        games.Add(Make.FolderGame(0, "Hades", Path.Combine(plain, "Hades", "hades.exe"), id));
        Register(plain, "Assassin's Creed Unity", 720);
        var service = new LibraryService(
            [new UbisoftScanner(() => _installs), new FolderScanner(new ExcludedProgramRepository(temp.Database), TimeProvider.System)],
            platforms, folders, games, new SettingsRepository(temp.Database));

        service.Refresh();
        service.Refresh();

        Assert.Equal((id, none), Assert.Single(folders.List()) is var f ? (f.Id, f.PlatformId) : default);
        Assert.True(Assert.Single(games.List()) is { IsInstalled: true, Name: "Hades" });
    }
}

public sealed class UbisoftProgramsTests : IDisposable
{
    private readonly string _path = $@"Software\Ludus.Tests\{Guid.NewGuid():N}";
    private readonly RegistryKey _root;

    public UbisoftProgramsTests() => _root = Registry.CurrentUser.CreateSubKey(_path);

    public void Dispose()
    {
        _root.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_path);
    }

    private void Write(string key, string value, object data)
    {
        using var created = _root.CreateSubKey(key);
        created.SetValue(value, data);
    }

    [Fact]
    public void Each_install_has_its_number_folder_and_name()
    {
        Write(@"SOFTWARE\Ubisoft\Launcher\Installs\273", "InstallDir", "J:/Ubisoft Games/AC IV/");
        Write(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Uplay Install 273", "DisplayName", "Assassin's Creed IV Black Flag");
        Write(@"SOFTWARE\Ubisoft\Launcher\Installs\568", "InstallDir", "J:/Ubisoft Games/The Division/");
        Write(@"SOFTWARE\Ubisoft\Launcher\Installs\7", "InstallDir", 7);
        Write(@"SOFTWARE\Ubisoft\Launcher\Installs\8", "Other", "x");
        Write(@"SOFTWARE\Ubisoft\Launcher\Installs\9 & x", "InstallDir", "J:/Odd/");

        Assert.Equal(
            [new(273, "J:/Ubisoft Games/AC IV/", "Assassin's Creed IV Black Flag"), new(568, "J:/Ubisoft Games/The Division/", null)],
            UbisoftPrograms.Read(_root).OrderBy(i => i.Id));
    }

    [Fact]
    public void Without_ubisoft_connect_there_are_no_games() => Assert.Empty(UbisoftPrograms.Read(_root));

    [Fact]
    public void The_real_list_can_be_read() => Assert.NotNull(UbisoftPrograms.Installs());
}
