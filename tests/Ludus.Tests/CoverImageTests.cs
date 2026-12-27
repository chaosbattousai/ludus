using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ludus.App.Views;

namespace Ludus.Tests;

public class CoverImageTests
{
    private static byte[] Picture(int width, int height)
    {
        var pixels = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr24, null, new byte[width * 3 * height], width * 3);
        var encoder = new BmpBitmapEncoder { Frames = { BitmapFrame.Create(pixels) } };
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    [Theory]
    [InlineData(460, 215, 460, 215)]
    [InlineData(1840, 860, 920, 430)]
    public void Another_format_becomes_a_PNG_not_wider_than_a_cover_needs(int width, int height, int newWidth, int newHeight)
    {
        var png = CoverImage.ToPng(Picture(width, height));

        Assert.Equal(Images.Png()[..8], png![..8]);
        var image = BitmapFrame.Create(new MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        Assert.Equal((newWidth, newHeight), (image.PixelWidth, image.PixelHeight));
    }

    [Fact]
    public void A_small_image_is_not_enlarged()
    {
        var image = Assert.IsAssignableFrom<BitmapSource>(CoverImage.Load(Picture(92, 43), 460));
        Assert.Equal((92, 43), (image.PixelWidth, image.PixelHeight));
    }

    [Fact]
    public void A_strip_that_would_take_all_the_memory_is_refused()
    {
        Assert.Null(CoverImage.Load(Picture(10, 2000), 460));
        Assert.Null(CoverImage.ToPng(Picture(10, 2000)));
    }

    [Fact]
    public void A_damaged_image_gives_nothing()
    {
        Assert.Null(CoverImage.ToPng(Images.WebP()));
        Assert.Null(CoverImage.Load(Images.Png(), 460));
    }
}
