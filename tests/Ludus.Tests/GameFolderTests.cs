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
}
