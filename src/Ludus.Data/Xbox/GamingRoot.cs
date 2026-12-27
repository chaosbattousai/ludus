using System.Buffers.Binary;
using System.Text;

namespace Ludus.Data.Xbox;

/// <summary>Reads the hidden file with which a drive names its folders of Xbox games.</summary>
public static class GamingRoot
{
    public const string FileName = ".GamingRoot";

    // The mark and how many folders follow, each one ending in a null.
    private const int HeaderLength = 8;

    /// <returns>Folders relative to the drive, or null when the content is not understood, for example because it is being written.</returns>
    public static IReadOnlyList<string>? Parse(byte[] content)
    {
        if (content.Length < HeaderLength || !content.AsSpan().StartsWith("RGBX"u8)) return null;

        var count = BinaryPrimitives.ReadUInt32LittleEndian(content.AsSpan(4));
        var folders = Encoding.Unicode.GetString(content, HeaderLength, content.Length - HeaderLength).Split('\0');
        // What follows the last null is not a folder.
        return count is 0 || count >= folders.Length ? null : folders.Take((int)count).Where(IsInsideDrive).ToList();
    }

    private static bool IsInsideDrive(string folder) =>
        folder.Length > 0 && !Path.IsPathRooted(folder) && !folder.Split('\\', '/').Any(part => part is "" or "." or "..");
}
