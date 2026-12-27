namespace Ludus.Data;

/// <summary>Told by the first bytes of the content.</summary>
internal static class ImageFormat
{
    private static readonly byte[] JpegStart = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngStart = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <returns>Null when it is not a format that a cover can have.</returns>
    public static string? ExtensionOf(ReadOnlySpan<byte> image) =>
        image.StartsWith(JpegStart) ? ".jpg" : image.StartsWith(PngStart) ? ".png" : null;

    public static bool IsWebP(ReadOnlySpan<byte> image) =>
        image.Length >= 12 && image.StartsWith("RIFF"u8) && image[8..].StartsWith("WEBP"u8);
}
