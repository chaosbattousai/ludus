using Ludus.Domain;

namespace Ludus.Tests;

public class ProgramChooserTests
{
    private static readonly string[] Excluded = ["unins", "setup", "redist"];

    private static string? Choose(params (string Path, long Size)[] files) =>
        ProgramChooser.Choose(files.Select(f => new ProgramFile(f.Path, f.Size)), Excluded);

    [Fact]
    public void The_largest_program_wins() =>
        Assert.Equal("tll.exe", Choose(("Launcher.exe", 1200), ("tll.exe", 58100), ("u4.exe", 56400)));

    [Fact]
    public void Excluded_texts_match_any_part_of_the_file_name_in_any_case() =>
        Assert.Equal("game.exe", Choose(("UNINS000.EXE", 900), ("vc_ReDist.x64.exe", 800), ("game.exe", 10)));

    [Fact]
    public void The_name_of_a_folder_excludes_nothing() =>
        Assert.Equal(@"Setup\game.exe", Choose((@"Setup\game.exe", 10)));

    [Fact]
    public void A_copy_in_a_subfolder_loses_to_the_one_closer_to_the_root() =>
        Assert.Equal("Ghost.exe", Choose((@"NoDVD\Epic Files\Ghost.exe", 28000), (@"NoDVD\GHOST.exe", 27950), ("Ghost.exe", 27900)));

    [Fact]
    public void A_smaller_program_closer_to_the_root_does_not_win_with_another_name() =>
        Assert.Equal(@"Game\Bin\TS4_x64.exe", Choose(("sims-4-updater.exe", 22700), (@"Game\Bin\TS4_x64.exe", 38300)));

    [Fact]
    public void With_the_same_size_the_closest_to_the_root_wins_and_then_the_first_path()
    {
        Assert.Equal("b.exe", Choose((@"LW\a.exe", 600), ("b.exe", 600)));
        Assert.Equal("a.exe", Choose(("b.exe", 600), ("a.exe", 600)));
    }

    [Fact]
    public void Without_programs_there_is_nothing_to_choose()
    {
        Assert.Null(Choose());
        Assert.Null(Choose(("setup.exe", 10)));
    }

    [Fact]
    public void An_empty_text_excludes_nothing() =>
        Assert.False(ProgramChooser.IsExcluded(@"C:\a\game.exe", [""]));
}
