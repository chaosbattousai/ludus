namespace Ludus.Data.Steam;

/// <summary>Reads the files of Steam while it may be writing them.</summary>
internal static class SteamFile
{
    /// <summary>With Steam open, the usual way of opening them is refused.</summary>
    public static string ReadShared(string file)
    {
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <returns>Null when it is missing or cannot be read.</returns>
    public static string? ReadText(string file)
    {
        try
        {
            return ReadShared(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}
