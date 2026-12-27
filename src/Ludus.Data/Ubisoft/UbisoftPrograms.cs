using System.Globalization;
using System.Security;
using Microsoft.Win32;

namespace Ludus.Data.Ubisoft;

/// <param name="Name">Null when Windows does not have it among its programs.</param>
public record UbisoftInstall(int Id, string Folder, string? Name);

/// <summary>The games that Ubisoft Connect has written in the registry. Only reads.</summary>
public static class UbisoftPrograms
{
    /// <summary>The program that owns the window of Ubisoft Connect.</summary>
    public const string WindowProgram = "upc.exe";

    private const string InstallsKey = @"SOFTWARE\Ubisoft\Launcher\Installs";
    private const string ProgramKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Uplay Install ";

    /// <returns>Null when the list cannot be read.</returns>
    public static IReadOnlyList<UbisoftInstall>? Installs()
    {
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            return Read(machine);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }

    internal static IReadOnlyList<UbisoftInstall> Read(RegistryKey root)
    {
        using var installs = root.OpenSubKey(InstallsKey);
        if (installs is null) return [];

        var found = new List<UbisoftInstall>();
        foreach (var key in installs.GetSubKeyNames())
        {
            using var install = installs.OpenSubKey(key);
            if (!int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ||
                install?.GetValue("InstallDir") is not string { Length: > 0 } folder) continue;

            using var program = root.OpenSubKey(ProgramKey + key);
            found.Add(new UbisoftInstall(id, folder, program?.GetValue("DisplayName") as string));
        }

        return found;
    }
}
