namespace Ludus.Domain;

/// <summary>What the folder of a game holds.</summary>
public static class GameFolder
{
    // Where Ubisoft and EA keep what they install before a game starts: DirectX, Visual C++ and so on.
    private static readonly string[] Installers = ["Support", "__Installer"];

    /// <summary>Whether that program is the game, or a part of it, and not one that its store runs to prepare it.</summary>
    public static bool IsProgramOf(string folder, string program) =>
        FolderPath.Contains(folder, program) && !Installers.Any(i => FolderPath.Contains(FolderPath.Normalize(folder) + '\\' + i, program));
}
