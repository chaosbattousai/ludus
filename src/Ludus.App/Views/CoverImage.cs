using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Ludus.App.Views;

internal static class CoverImage
{
    /// <summary>The width of the large covers; more would only take space.</summary>
    private const int MaxPixels = 920;

    /// <summary>A long strip would be decoded much taller than any screen, and take all the memory.</summary>
    private const int MaxTimesTaller = 10;

    /// <summary>Works in any thread and leaves the file free to be replaced.</summary>
    /// <param name="width">In pixels; decoding smaller saves memory.</param>
    /// <returns>Null when it cannot be read, and then the tile shows the name.</returns>
    public static ImageSource? Load(string path, int width) => Try(() =>
    {
        using var file = File.OpenRead(path);
        return Decode(file, width);
    });

    /// <returns>Null when it cannot be read.</returns>
    public static ImageSource? Load(byte[] data, int width) => Try(() => Decode(new MemoryStream(data), width));

    /// <summary>For the formats that covers are not kept in. Which ones it reads depends on Windows.</summary>
    /// <returns>Null when it cannot be read.</returns>
    public static byte[]? ToPng(byte[] data) => Try(() =>
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Decode(new MemoryStream(data), MaxPixels)));
        using var png = new MemoryStream();
        encoder.Save(png);
        return png.ToArray();
    });

    /// <param name="width">At most: a smaller image stays as it is.</param>
    private static BitmapImage Decode(Stream stream, int width)
    {
        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        if (frame.PixelHeight / MaxTimesTaller >= frame.PixelWidth) throw new InvalidDataException("Too tall for a cover.");
        width = Math.Min(width, frame.PixelWidth);
        stream.Position = 0;

        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        image.DecodePixelWidth = width;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static T? Try<T>(Func<T> read) where T : class
    {
        try
        {
            return read();
        }
        catch (Exception)
        {
            // A damaged image fails in many ways, and none of them is worth more than a game without cover.
            return null;
        }
    }
}
