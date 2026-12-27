using System.ComponentModel;
using System.Diagnostics;
using Ludus.Domain;

namespace Ludus.App.Controllers;

/// <summary>Opens a game the way a double click in Explorer would.</summary>
public class ShellGameLauncher : IGameLauncher
{
    public bool Launch(Game game)
    {
        try
        {
            var start = new ProcessStartInfo(game.LaunchTarget, game.LaunchArguments ?? "") { UseShellExecute = true };
            // Many games look for their files in the folder they are started from.
            if (File.Exists(game.LaunchTarget)) start.WorkingDirectory = Path.GetDirectoryName(game.LaunchTarget)!;
            using var process = Process.Start(start);
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or FileNotFoundException or InvalidOperationException)
        {
            return false;
        }
    }
}
