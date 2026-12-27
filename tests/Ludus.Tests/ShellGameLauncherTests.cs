using Ludus.App.Controllers;

namespace Ludus.Tests;

public sealed class ShellGameLauncherTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void A_missing_program_is_a_failure_not_an_error() =>
        Assert.False(new ShellGameLauncher().Launch(Make.ManualGame(1, "X") with { LaunchTarget = _temp.Path("missing.exe") }));

    [Fact]
    public async Task A_program_starts_in_its_own_folder_with_its_arguments()
    {
        _temp.Write("game.cmd", "@cd > ran.txt\r\n@echo %1>> ran.txt\r\n"u8.ToArray());
        Assert.True(new ShellGameLauncher().Launch(
            Make.ManualGame(1, "X") with { LaunchTarget = _temp.Path("game.cmd"), LaunchArguments = "-window" }));

        var lines = Array.Empty<string>();
        for (var i = 0; i < 50 && lines.Length < 2; i++)
        {
            await Task.Delay(100);
            try { lines = File.ReadAllLines(_temp.Path("ran.txt")); } catch (IOException) { }
        }

        Assert.Equal([Path.GetDirectoryName(_temp.Path("game.cmd"))!, "-window"], lines);
    }
}
