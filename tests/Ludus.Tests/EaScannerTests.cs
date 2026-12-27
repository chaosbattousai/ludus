using System.Text;
using Ludus.Data.Ea;
using Ludus.Domain;
using Microsoft.Win32;

namespace Ludus.Tests;

public sealed class EaScannerTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private List<string>? _installed = [];

    public void Dispose() => _temp.Dispose();

    private string J => _temp.Path("J", "EA Games");

    private string X => _temp.Path("X", "EA Games");

    private static string MissingDrive => Enumerable.Range('A', 26).Select(c => $@"{(char)c}:\").First(d => !Directory.Exists(d));

    private ScanOutput Scan(LibraryFolder[] known, params Game[] games) => new EaScanner(() => _installed).Scan(known, games);

    private ScanOutput Scan() => Scan([]);

    /// <summary>As Windows keeps it: with a bar at the end.</summary>
    private void Register(string library, string folder) => _installed!.Add(Path.Combine(library, folder) + '\\');

    private static string Titles(params (string Locale, string Text)[] titles) =>
        string.Concat(titles.Select(t => $"<gameTitle locale=\"{t.Locale}\">{t.Text}</gameTitle>"));

    private string Describe(string library, string folder, string ids, string titles) =>
        _temp.Write(Path.Combine(library, folder, "__Installer", "installerdata.xml"), $"""
            <?xml version='1.0' encoding='utf-8'?>
            <DiPManifest version="4.0">
              <runtime><launcher><contentID /></launcher><launcher><contentID>other</contentID></launcher></runtime>
              <contentIDs>{ids}</contentIDs>
              <gameTitles>{titles}</gameTitles>
            </DiPManifest>
            """);

    private void Install(string library, string folder, string id)
    {
        Register(library, folder);
        Describe(library, folder, $"<contentID>{id}</contentID><contentID>{id}_oa</contentID>", Titles(("en_US", folder)));
    }

    private LibraryFolder Known(string path, bool enabled = true, bool detected = true) => new(1, Make.Ea.Id, path, enabled, detected);

    private static IEnumerable<string> Names(ScanOutput scan) => scan.Libraries.SelectMany(l => l.Games).Select(g => g.Name).Order();

    [Fact]
    public void The_folders_of_the_installed_games_are_detected_and_read()
    {
        Install(J, "F1 25", "1");
        Install(J, "Need for Speed", "2");
        Install(X, "EA SPORTS FC 26", "3");

        var scan = Scan();

        Assert.Equal([J, X], scan.DetectedFolders);
        Assert.Equal(["EA SPORTS FC 26", "F1 25", "Need for Speed"], Names(scan));
        Assert.All(scan.Libraries, l => Assert.True(l.WasRead));
    }

    [Fact]
    public void A_game_opens_through_the_ea_app()
    {
        Register(J, "F1 25");
        Describe(J, "F1 25", "<contentID> </contentID><contentID>16425845</contentID><contentID>16425845_oa</contentID>",
            Titles(("es_ES", "Fórmula 1 25"), ("en_US", "F1® 25")));

        Assert.Equal(
            new ScannedGame("16425845", "F1 25", "origin2://game/launch?offerIds=16425845", null) { FolderName = "F1 25" },
            Assert.Single(Scan().Libraries.Single().Games));
    }

    [Fact]
    public void An_id_cannot_change_the_address()
    {
        Register(J, "Odd");
        Describe(J, "Odd", "<contentID>1&amp;x= y</contentID>", "");

        Assert.Equal("origin2://game/launch?offerIds=1%26x%3D%20y", Assert.Single(Scan().Libraries.Single().Games).LaunchTarget);
    }

    [Theory]
    [InlineData("de_DE", "Die Sims™ 4", "Die Sims 4")]
    [InlineData("en_US", " ™ ", "The Sims 4")]
    [InlineData(null, "", "The Sims 4")]
    public void Without_an_english_title_any_other_and_then_the_folder_give_the_name(string? locale, string title, string expected)
    {
        Register(J, "The Sims 4");
        Describe(J, "The Sims 4", "<contentID>1</contentID>", locale is null ? "" : Titles((locale, title)));

        Assert.Equal([expected], Names(Scan()));
    }

    [Theory]
    [InlineData("Battlefield™ V", "Battlefield V")]
    [InlineData("™", "™")]
    public void The_name_of_the_folder_is_cleaned_too(string folder, string expected)
    {
        Register(J, folder);
        Describe(J, folder, "<contentID>1</contentID>", "");

        var game = Assert.Single(Scan().Libraries.Single().Games);
        Assert.Equal((expected, folder), (game.Name, game.FolderName));
    }

    [Fact]
    public void Leftovers_and_files_without_an_id_are_not_games()
    {
        Install(J, "F1 25", "1");
        Directory.CreateDirectory(Path.Combine(J, "FIFA 23"));
        Describe(J, "No id", "", Titles(("en_US", "No id")));

        var library = Assert.Single(Scan().Libraries);

        Assert.True(library.WasRead);
        Assert.Equal("F1 25", Assert.Single(library.Games).Name);
    }

    [Fact]
    public void A_missing_drive_is_detected_and_not_read()
    {
        var gone = Path.Combine(MissingDrive, "EA Games");
        Register(gone, "F1 25");

        var scan = Scan();

        Assert.Equal([gone], scan.DetectedFolders);
        Assert.False(Assert.Single(scan.Libraries).WasRead);
    }

    [Fact]
    public void A_folder_deleted_by_hand_is_no_longer_detected()
    {
        Register(J, "F1 25");

        var scan = Scan([Known(J)]);

        Assert.Empty(scan.DetectedFolders!);
        Assert.Empty(scan.Libraries);
    }

    [Fact]
    public void A_leftover_in_a_plain_folder_does_not_make_it_a_folder_of_ea()
    {
        var plain = _temp.Path("J", "Games");
        Directory.CreateDirectory(Path.Combine(plain, "Hades"));
        Register(plain, "INSIDE");

        Assert.Empty(Scan().DetectedFolders!);
    }

    [Fact]
    public void A_game_in_the_root_of_a_drive_does_not_make_it_a_folder_of_games()
    {
        _installed!.AddRange([@"C:\F1 25\", @"C:\", "", "F1 25", "  ", "a\0b"]);

        Assert.Empty(Scan().DetectedFolders!);
    }

    [Fact]
    public void A_game_that_steam_installed_is_left_to_steam()
    {
        Install(_temp.Path("X", "steamapps", "common"), "F1 25", "1");

        Assert.Empty(Scan().DetectedFolders!);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_detected_folder_stays_while_it_has_games(bool isEnabled)
    {
        Install(J, "Need for Speed", "2");
        _installed!.Clear();

        var scan = Scan([Known(J, isEnabled)]);

        Assert.Equal([J], scan.DetectedFolders);
        Assert.Equal(isEnabled ? ["Need for Speed"] : [], Names(scan));
    }

    [Fact]
    public void A_detected_folder_on_a_missing_drive_stays()
    {
        var gone = Path.Combine(MissingDrive, "EA Games");
        Assert.Equal([gone], Scan([Known(gone)]).DetectedFolders);
    }

    [Fact]
    public void Without_the_list_of_windows_the_known_folders_are_still_read()
    {
        Install(J, "F1 25", "1");
        _installed = null;

        var scan = Scan([Known(J)]);

        Assert.Null(scan.DetectedFolders);
        Assert.Equal(["F1 25"], Names(scan));
    }

    [Fact]
    public void A_disabled_folder_is_detected_and_not_read()
    {
        Install(J, "F1 25", "1");

        var scan = Scan([Known(J, enabled: false)]);

        Assert.Single(scan.DetectedFolders!);
        Assert.Empty(scan.Libraries);
    }

    [Fact]
    public void A_folder_added_by_hand_is_read_and_not_detected()
    {
        Install(J, "F1 25", "1");
        _installed!.Clear();

        var scan = Scan([Known(J, detected: false)]);

        Assert.Empty(scan.DetectedFolders!);
        Assert.Equal(["F1 25"], Names(scan));
    }

    [Fact]
    public void A_file_being_written_keeps_a_known_game()
    {
        Install(J, "F1 25", "1");
        File.WriteAllText(Path.Combine(J, "F1 25", "__Installer", "installerdata.xml"), "<DiPManifest>", Encoding.UTF8);

        Assert.Empty(Names(Scan()));
        var known = Make.SteamGame(1, "Mío") with { PlatformId = Make.Ea.Id, FolderName = "F1 25" };
        Assert.Equal(["Mío"], Names(Scan([], known)));
    }
}

public sealed class EaProgramsTests : IDisposable
{
    private readonly string _path = $@"Software\Ludus.Tests\{Guid.NewGuid():N}";
    private readonly RegistryKey _programs;

    public EaProgramsTests() => _programs = Registry.CurrentUser.CreateSubKey(_path);

    public void Dispose()
    {
        _programs.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_path);
    }

    private void Program(string name, string? uninstall, object? folder)
    {
        using var program = _programs.CreateSubKey(name);
        if (uninstall is not null) program.SetValue("UninstallString", uninstall);
        if (folder is not null) program.SetValue("InstallLocation", folder);
    }

    [Fact]
    public void Only_the_games_of_ea_with_a_folder_count()
    {
        const string ea = @"""C:\Program Files\Common Files\EAInstaller\F1_25\Cleanup.exe"" uninstall_game -autologging";
        Program("1", ea, @"J:\EA Games\F1 25\");
        Program("2", @"""J:\Games\NFS\uninstall.exe""", @"J:\Games\NFS");
        Program("3", ea, null);
        Program("4", ea, "");
        Program("5", ea, 7);
        Program("6", null, @"J:\Other");
        Program("7", ea.ToUpperInvariant(), @"X:\EA Games\FC 26\");

        Assert.Equal([@"J:\EA Games\F1 25\", @"X:\EA Games\FC 26\"], EaPrograms.Read(_programs));
    }

    [Fact]
    public void The_real_list_can_be_read() => Assert.NotNull(EaPrograms.InstallFolders());
}
