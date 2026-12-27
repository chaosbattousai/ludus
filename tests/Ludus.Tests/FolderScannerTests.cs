using System.Security.AccessControl;
using System.Security.Principal;
using Ludus.Data.Folders;
using Ludus.Domain;

namespace Ludus.Tests;

public sealed class FolderScannerTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly FakeExclusions _excluded = new("unins", "setup");
    private readonly List<Game> _known = [];

    public void Dispose() => _temp.Dispose();

    private string Root => _temp.Path("Games");

    private string Program(string relative, int size = 10) => _temp.Write(Path.Combine("Games", relative), new byte[size]);

    /// <summary>As if the game had been there for days, so it is no longer being copied.</summary>
    private void Age(string game, double hours = 48) =>
        Directory.SetCreationTimeUtc(Path.Combine(Root, game), DateTime.UtcNow.AddHours(-hours));

    private LibraryFolder Folder(bool enabled = true) => new(1, Make.None.Id, Root, enabled, false);

    private ScanOutput Scan(params LibraryFolder[] folders) => new FolderScanner(_excluded, TimeProvider.System).Scan(folders, _known);

    private IReadOnlyList<ScannedGame> Games() => Assert.Single(Scan(Folder()).Libraries).Games;

    private ScannedGame Only => Assert.Single(Games());

    private static Game Known(string name, string target) => Make.FolderGame(1, name, target) with { ProgramSearchedAt = DateTime.UtcNow };

    [Fact]
    public void Each_subfolder_with_a_program_is_a_game()
    {
        var big = Program(@"God of War\GoW.exe", 50);
        Program(@"God of War\unins000.exe", 90);
        Program(@"Only setup\setup.exe");
        Program(@"Music\song.mp3");
        Program("loose.exe");
        Directory.CreateDirectory(Path.Combine(Root, "Empty"));
        Program(@"Hidden\a.exe");
        File.SetAttributes(Path.Combine(Root, "Hidden"), FileAttributes.Hidden | FileAttributes.Directory);

        var scan = Scan(Folder());

        Assert.Equal("none", new FolderScanner(_excluded, TimeProvider.System).PlatformCode);
        Assert.NotNull(scan.DetectedFolders);
        Assert.Empty(scan.DetectedFolders);
        var library = Assert.Single(scan.Libraries);
        Assert.Equal((Root, true), (library.Path, library.WasRead));
        var game = Assert.Single(library.Games);
        Assert.Equal(("god of war", "God of War", big), (game.ExternalId, game.Name, game.LaunchTarget));
    }

    [Theory]
    [InlineData("Store", @"Content\appxmanifest.xml")]
    [InlineData("Store", @"__Installer\installerdata.xml")]
    [InlineData("XboxGames", "none")]
    [InlineData("ea games", "none")]
    [InlineData("Store", "uplay_install.manifest")]
    [InlineData("Ubisoft Games", "none")]
    public void A_folder_of_games_of_a_store_is_not_a_game(string store, string descriptor)
    {
        Program($@"{store}\GameSave\save.dat");
        Program($@"{store}\Replaced\{descriptor}");
        Program($@"{store}\Replaced\Content\game.exe");
        Program($@"{store}\Other\{descriptor}");
        Program(@"Stray\stray.exe");
        Assert.Equal("Stray", Only.Name);
    }

    [Theory]
    [InlineData(@"The Sims 4\")]
    [InlineData(@"The Sims 4\The Sims 4 v1\")]
    public void A_copied_game_with_the_file_of_its_store_is_still_a_game(string folder)
    {
        Program(folder + @"__Installer\installerdata.xml");
        Program(folder + @"Game\Bin\TS4.exe");
        Assert.Equal("The Sims 4", Only.Name);
    }

    [Fact]
    public void A_program_deep_inside_is_found()
    {
        Program(@"Sims\updater.exe", 20);
        var deep = Program(@"Sims\Game\Bin\TS4.exe", 40);
        Assert.Equal(deep, Only.LaunchTarget);
    }

    [Fact]
    public void A_disabled_folder_is_not_read_and_a_missing_one_was_not_read()
    {
        Program(@"A\a.exe");
        Assert.Empty(Scan(Folder(enabled: false)).Libraries);
        var missing = Assert.Single(Scan(Folder() with { Path = _temp.Path("Gone") }).Libraries);
        Assert.False(missing.WasRead);
        Assert.Empty(missing.Games);
    }

    [Fact]
    public void A_known_program_is_kept_without_searching_again()
    {
        var target = Program(@"A\a.exe");
        Program(@"A\larger.exe", 99);
        Age("A");
        _known.Add(Known("A", target));
        // Null says that nothing was searched.
        Assert.Equal(new ScannedGame("a", "A", null, null), Only);
    }

    [Fact]
    public void It_searches_again_when_the_program_is_gone()
    {
        var other = Program(@"A\b.exe");
        Age("A");
        _known.Add(Known("A", Path.Combine(Root, "A", "a.exe")));
        Assert.Equal(other, Only.LaunchTarget);
    }

    [Fact]
    public void It_searches_again_when_the_program_is_excluded_now()
    {
        var tool = Program(@"A\InitTool.exe", 99);
        var game = Program(@"A\a.exe");
        Age("A");
        _known.Add(Known("A", tool));
        _excluded.Add(new ExcludedProgram(0, "inittool"));
        Assert.Equal(game, Only.LaunchTarget);
    }

    [Fact]
    public void It_searches_again_when_the_game_was_not_installed()
    {
        var old = Program(@"A\a.exe");
        var larger = Program(@"A\larger.exe", 99);
        Age("A");
        _known.Add(Known("A", old) with { IsInstalled = false });
        Assert.Equal(larger, Only.LaunchTarget);
    }

    [Fact]
    public void It_searches_until_one_search_was_done_a_day_after_the_folder_appeared()
    {
        var first = Program(@"A\tool.exe");
        var final = Program(@"A\game.exe", 99);
        // Copied two days ago and seen only then, with the PC off since.
        _known.Add(Known("A", first) with { ProgramSearchedAt = DateTime.UtcNow.AddHours(-47) });
        Age("A", hours: 48);
        Assert.Equal(final, Only.LaunchTarget);

        _known[0] = Known("A", first) with { ProgramSearchedAt = DateTime.UtcNow.AddHours(-23) };
        Assert.Null(Only.LaunchTarget);
        _known[0] = Known("A", first) with { ProgramSearchedAt = null };
        Assert.Equal(final, Only.LaunchTarget);
    }

    [Fact]
    public void A_search_says_when_it_was_done()
    {
        Program(@"A\a.exe");
        Assert.Equal(DateTime.UtcNow, Only.ProgramSearchedAt!.Value, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public void A_steam_library_inside_is_not_a_game()
    {
        Program(@"SteamLibrary\steamapps\common\Sifu\Sifu.exe");
        Assert.Empty(Games());
    }

    [Fact]
    public void A_game_whose_chosen_program_is_gone_leaves_when_nothing_is_left_to_open()
    {
        Program(@"A\saves\slot1.sav");
        _known.Add(Known("A", Path.Combine(Root, "A", "mine.exe")) with { IsTargetCustom = true });
        Assert.Empty(Games());
    }

    [Fact]
    public void A_program_in_another_drive_is_searched_again_when_the_game_moved()
    {
        var elsewhere = _temp.Write(@"Old\A\a.exe", new byte[10]);
        var here = Program(@"A\a.exe");
        Age("A");
        _known.Add(Known("A", elsewhere));
        Assert.Equal(here, Only.LaunchTarget);
    }

    [Fact]
    public void A_program_chosen_by_the_user_is_never_searched()
    {
        Program(@"A\a.exe");
        _known.Add(Known("A", @"Z:\gone\mine.exe") with { IsTargetCustom = true });
        Assert.Null(Only.LaunchTarget);
    }

    [Fact]
    public void An_address_chosen_by_the_user_is_kept()
    {
        Program(@"A\readme.txt");
        _known.Add(Known("A", "steam://rungameid/10") with { IsTargetCustom = true });
        Assert.Null(Only.LaunchTarget);
    }

    [Fact]
    public void An_empty_program_is_searched()
    {
        var found = Program(@"A\a.exe");
        Age("A");
        _known.Add(Known("A", ""));
        Assert.Equal(found, Only.LaunchTarget);
    }

    [Fact]
    public void A_link_inside_a_game_is_not_followed()
    {
        var game = Program(@"A\a.exe");
        _temp.Write(@"Outside\huge.exe", new byte[999]);
        var link = Path.Combine(Root, "A", "link");
        using var make = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
            "cmd.exe", $"/c mklink /J \"{link}\" \"{_temp.Path("Outside")}\"") { CreateNoWindow = true, RedirectStandardOutput = true })!;
        make.WaitForExit();
        Assert.True(Directory.Exists(link));

        Assert.Equal(game, Only.LaunchTarget);

        // Without this, cleaning up would go through the link.
        Directory.Delete(link);
    }

    [Fact]
    public void A_subfolder_that_cannot_be_read_keeps_its_known_game()
    {
        var target = Program(@"A\a.exe");
        Program(@"B\b.exe");
        _known.Add(Known("A", target));
        var folder = new DirectoryInfo(Path.Combine(Root, "A"));
        var deny = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny);
        var security = folder.GetAccessControl();
        security.AddAccessRule(deny);
        folder.SetAccessControl(security);
        try
        {
            Assert.Equal([null, Path.Combine(Root, "B", "b.exe")], Games().Select(g => g.LaunchTarget));
        }
        finally
        {
            security.RemoveAccessRule(deny);
            folder.SetAccessControl(security);
        }
    }

    [Fact]
    public void A_drive_that_goes_away_during_the_scan_counts_as_not_read()
    {
        _known.Add(Known("A", Program(@"A\a.exe")));
        _known.Add(Known("B", Program(@"B\b.exe")));
        // The age of the first game is asked in the middle of the scan.
        var clock = new ActingClock(() => Directory.Delete(Root, recursive: true));

        var library = Assert.Single(new FolderScanner(_excluded, clock).Scan([Folder()], _known).Libraries);

        Assert.False(library.WasRead);
    }

    private sealed class ActingClock(Action act) : TimeProvider
    {
        private Action? _act = act;

        public override DateTimeOffset GetUtcNow()
        {
            var action = _act;
            _act = null;
            action?.Invoke();
            return DateTimeOffset.UtcNow;
        }
    }

    [Fact]
    public void Two_folders_are_two_libraries()
    {
        Program(@"A\a.exe");
        _temp.Write(@"More\B\b.exe", new byte[5]);
        var scan = Scan(Folder(), new LibraryFolder(2, Make.None.Id, _temp.Path("More"), true, false));
        Assert.Equal(["A", "B"], scan.Libraries.SelectMany(l => l.Games).Select(g => g.Name));
    }
}
