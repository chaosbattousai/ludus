namespace Ludus.Domain;

/// <summary>Compares Windows folders written in different ways.</summary>
public static class FolderPath
{
    public static string Normalize(string path) => path.Trim().Replace('/', '\\').TrimEnd('\\');

    public static bool AreSame(string a, string b) =>
        string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

    public static bool Contains(string folder, string file) =>
        file.StartsWith(Normalize(folder) + '\\', StringComparison.OrdinalIgnoreCase);
}
