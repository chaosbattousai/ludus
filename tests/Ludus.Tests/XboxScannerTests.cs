using System.Text;
using Ludus.Data.Xbox;
using Ludus.Domain;

namespace Ludus.Tests;

public class GamingRootTests
{
    private static byte[] File(params string[] folders) =>
        [.. "RGBX"u8, (byte)folders.Length, 0, 0, 0, .. folders.SelectMany(f => Encoding.Unicode.GetBytes(f + '\0'))];

    [Fact]
    public void Names_the_folders()
    {
        Assert.Equal(["XboxGames"], GamingRoot.Parse(File("XboxGames")));
        Assert.Equal(["XboxGames", @"Más\Juegos"], GamingRoot.Parse(File("XboxGames", @"Más\Juegos")));
    }

    [Fact]
    public void Anything_else_is_not_understood_or_gives_none()
    {
        Assert.Null(GamingRoot.Parse([]));
        Assert.Null(GamingRoot.Parse("RGBX"u8.ToArray()));
        Assert.Null(GamingRoot.Parse(Encoding.UTF8.GetBytes("not the expected file at all")));
        // Cut while it was being written.
        Assert.Null(GamingRoot.Parse(File("XboxGames")[..^4]));
        // The whole drive is not a folder of games, and one outside of it is not of this drive.
        Assert.Empty(GamingRoot.Parse(File(@"\", ".", @"..\Other", @"C:\Other", @"\Other"))!);
    }
}

public class PackageFamilyTests
{
    [Theory]
    [InlineData("Microsoft.ForteBaseGame", "CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US",
        "Microsoft.ForteBaseGame_8wekyb3d8bbwe")]
    [InlineData("F024294D.GAMEResidentEvil2biohazard2", "CN=46AF37A2-FE67-4EE8-8DC6-2F0CD870A108",
        "F024294D.GAMEResidentEvil2biohazard2_8fty0by30jkny")]
    public void Adds_what_windows_derives_from_the_publisher(string name, string publisher, string expected) =>
        Assert.Equal(expected, PackageFamily.NameOf(name, publisher));
}

public sealed class XboxScannerTests : IDisposable
{
    private const string Publisher = "CN=46AF37A2-FE67-4EE8-8DC6-2F0CD870A108";

    private readonly TempFolder _temp = new();
    private readonly List<string> _drives = [];

    public XboxScannerTests()
    {
        foreach (var drive in new[] { "J", "X" })
        {
            Directory.CreateDirectory(_temp.Path(drive));
            _drives.Add(_temp.Path(drive));
        }
    }

    public void Dispose() => _temp.Dispose();

    private ScanOutput Scan(params LibraryFolder[] known) => Scan(known, []);

    private ScanOutput Scan(LibraryFolder[] known, params Game[] games) => new XboxScanner(() => _drives).Scan(known, games);

    private void Marker(string drive, string folder = "XboxGames", bool create = true)
    {
        _temp.Write($@"{drive}\.GamingRoot", [.. "RGBX"u8, 1, 0, 0, 0, .. Encoding.Unicode.GetBytes(folder + '\0')]);
        if (create) Directory.CreateDirectory(_temp.Path(drive, folder));
    }

    private string Install(string library, string folder, string id, string name, string app = "Game") =>
        _temp.Write($@"{library}\{folder}\Content\appxmanifest.xml", $"""
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Identity Name="{id}" Publisher="{Publisher}" Version="1.0.0.0" />
              <Properties><DisplayName>{name}</DisplayName></Properties>
              <Applications><Application Id="{app}" Executable="GameLaunchHelper.exe" /></Applications>
            </Package>
            """);

    private LibraryFolder Known(string drive, bool enabled = true, bool detected = true) =>
        new(1, 3, _temp.Path(drive, "XboxGames"), enabled, detected);

    private static Game Stored(string id, string folder) =>
        Make.SteamGame(1, "Mío") with { PlatformId = 3, ExternalId = id, FolderName = folder };

    private static IEnumerable<string> Names(ScanOutput scan) => scan.Libraries.SelectMany(l => l.Games).Select(g => g.Name).Order();

    [Fact]
    public void Every_drive_gives_its_games()
    {
        Marker("J");
        Marker("X", "Juegos");
        Install(@"J\XboxGames", "Replaced", "Replaced", "Replaced");
        Install(@"X\Juegos", "Hogwarts Legacy", "PHX", "Hogwarts Legacy");

        var scan = Scan();

        Assert.Equal([_temp.Path("J", "XboxGames"), _temp.Path("X", "Juegos")], scan.DetectedFolders);
        Assert.Equal(["Hogwarts Legacy", "Replaced"], Names(scan));
        Assert.All(scan.Libraries, l => Assert.True(l.WasRead));
    }

    [Fact]
    public void A_game_opens_like_from_the_start_menu()
    {
        Marker("J");
        Install(@"J\XboxGames", "RESIDENT EVIL 2", "Capcom.RE2", "Resident Evil 2 &amp; más", "re2");

        var game = Assert.Single(Scan().Libraries.Single().Games);

        Assert.Equal(
            new ScannedGame("Capcom.RE2_8fty0by30jkny", "Resident Evil 2 & más", @"shell:AppsFolder\Capcom.RE2_8fty0by30jkny!re2", null)
            {
                FolderName = "RESIDENT EVIL 2"
            },
            game);
    }

    [Theory]
    [InlineData("ms-resource:AppName")]
    [InlineData(" ")]
    public void Without_a_readable_name_the_folder_gives_it(string name)
    {
        Marker("J");
        Install(@"J\XboxGames", "INSIDE", "Playdead", name);

        Assert.Equal(["INSIDE"], Names(Scan()));
    }

    [Fact]
    public void Leftovers_saves_and_add_ons_are_not_games()
    {
        Marker("J");
        Directory.CreateDirectory(_temp.Path("J", "XboxGames", "Clair Obscur- Expedition 33"));
        Directory.CreateDirectory(_temp.Path("J", "XboxGames", "GameSave", "wgs"));
        Directory.CreateDirectory(_temp.Path("J", "XboxGames", "Empty", "Content"));
        _temp.Write(@"J\XboxGames\Pack\Content\appxmanifest.xml",
            $"""<Package><Identity Name="Pack" Publisher="{Publisher}"/><Properties><DisplayName>Pack</DisplayName></Properties></Package>""");

        var library = Assert.Single(Scan().Libraries);

        Assert.True(library.WasRead);
        Assert.Empty(library.Games);
    }

    [Fact]
    public void Drives_without_the_folder_give_nothing()
    {
        Marker("J", create: false);

        var scan = Scan(Known("J"));

        Assert.Empty(scan.DetectedFolders!);
        Assert.Empty(scan.Libraries);
    }

    [Theory]
    [InlineData("")]
    [InlineData("RGB")]
    [InlineData("something else")]
    public void A_marker_that_is_not_understood_keeps_the_known_folder(string content)
    {
        Install(@"J\XboxGames", "Replaced", "Replaced", "Replaced");
        _temp.Write(@"J\.GamingRoot", content);

        var scan = Scan(Known("J"));
        Assert.Single(scan.DetectedFolders!);
        Assert.Equal(["Replaced"], Names(scan));

        Assert.Single(Scan(Known("J", enabled: false)).DetectedFolders!);
    }

    [Fact]
    public void A_missing_drive_keeps_its_folder_without_reading_it()
    {
        Marker("J");
        _drives.Remove(_temp.Path("X"));

        var scan = Scan(Known("X"));

        Assert.Equal([_temp.Path("J", "XboxGames"), _temp.Path("X", "XboxGames")], scan.DetectedFolders);
        Assert.False(scan.Libraries.Single(l => l.Path == _temp.Path("X", "XboxGames")).WasRead);
    }

    [Fact]
    public void A_marker_that_cannot_be_read_keeps_the_known_folder()
    {
        Marker("J");
        Install(@"J\XboxGames", "Replaced", "Replaced", "Replaced");
        using var inUse = new FileStream(_temp.Path("J", ".GamingRoot"), FileMode.Open, FileAccess.Read, FileShare.None);

        var scan = Scan(Known("J"));

        Assert.Equal([_temp.Path("J", "XboxGames")], scan.DetectedFolders);
        Assert.Equal(["Replaced"], Names(scan));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_manifest_that_cannot_be_read_keeps_only_a_known_game(bool isLocked)
    {
        Marker("J");
        Install(@"J\XboxGames", "Replaced", "Replaced", "Replaced");
        var file = Install(@"J\XboxGames", "INSIDE", "Playdead", "INSIDE");
        if (!isLocked) File.WriteAllText(file, "<Package><Identity");
        using var inUse = isLocked ? new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None) : null;

        Assert.Equal(["Replaced"], Names(Scan()));

        var games = Assert.Single(Scan([], Stored("known", "inside")).Libraries).Games;
        Assert.Equal(new ScannedGame("known", "Mío", null, null) { FolderName = "INSIDE" }, games.Single(g => g.ExternalId == "known"));
        Assert.Single(Assert.Single(Scan([], Stored("known", "INSIDE") with { IsInstalled = false }).Libraries).Games);
    }

    [Fact]
    public void A_disabled_folder_is_detected_and_not_read()
    {
        Marker("J");
        Install(@"J\XboxGames", "Replaced", "Replaced", "Replaced");

        var scan = Scan(Known("J", enabled: false));

        Assert.Single(scan.DetectedFolders!);
        Assert.Empty(scan.Libraries);
    }

    [Fact]
    public void A_folder_added_by_hand_is_read_and_not_detected()
    {
        Install(@"J\XboxGames", "Replaced", "Replaced", "Replaced");

        var scan = Scan(Known("J", detected: false));

        Assert.Empty(scan.DetectedFolders!);
        Assert.Equal(["Replaced"], Names(scan));
    }
}
