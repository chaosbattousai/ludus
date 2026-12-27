using System.Security;
using Microsoft.Win32;

namespace Ludus.Data.Ea;

/// <summary>The EA games among the installed programs of Windows. Only reads.</summary>
public static class EaPrograms
{
    /// <summary>The program that owns the window of the EA app.</summary>
    public const string WindowProgram = "EADesktop.exe";

    private const string Programs = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    // Every game of the EA app is removed by this program.
    private const string Uninstaller = "EAInstaller";

    /// <returns>The folder of each game, or null when the list cannot be read.</returns>
    public static IReadOnlyList<string>? InstallFolders()
    {
        try
        {
            return new[] { RegistryView.Registry64, RegistryView.Registry32 }.SelectMany(ReadView).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }

    private static IReadOnlyList<string> ReadView(RegistryView view)
    {
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
        using var programs = machine.OpenSubKey(Programs);
        return programs is null ? [] : Read(programs);
    }

    internal static IReadOnlyList<string> Read(RegistryKey programs)
    {
        var folders = new List<string>();
        foreach (var name in programs.GetSubKeyNames())
        {
            using var program = Open(programs, name);
            if (program?.GetValue("UninstallString") is string command && command.Contains(Uninstaller, StringComparison.OrdinalIgnoreCase) &&
                program.GetValue("InstallLocation") is string { Length: > 0 } folder)
            {
                folders.Add(folder);
            }
        }

        return folders;
    }

    /// <summary>One program that its owner closed to other users must not hide the rest.</summary>
    private static RegistryKey? Open(RegistryKey programs, string name)
    {
        try
        {
            return programs.OpenSubKey(name);
        }
        catch (SecurityException)
        {
            return null;
        }
    }
}
