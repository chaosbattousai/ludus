using System.IO;
namespace Ludus.Tests;

/// <summary>A folder of its own for each test, so nothing real is read or written.</summary>
internal sealed class TempFolder : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("ludus_").FullName;

    public string Path(params string[] parts) => System.IO.Path.Combine([Root, .. parts]);

    public string Write(string relative, string text) => Write(relative, System.Text.Encoding.UTF8.GetBytes(text));

    public string Write(string relative, byte[] bytes)
    {
        var path = Path(relative);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    public void Dispose() => Directory.Delete(Root, true);
}

/// <summary>The smallest bytes that pass for each kind of image.</summary>
internal static class Images
{
    public static byte[] Jpeg(byte mark = 0) => [0xFF, 0xD8, 0xFF, 0xE0, mark];
    public static byte[] WebP(byte mark = 0) => [.. "RIFF"u8, 1, 0, 0, 0, .. "WEBP"u8, mark];
    public static byte[] Png(byte mark = 0) => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, mark];
}
