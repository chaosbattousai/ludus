using System.IO;
using Ludus.Data;

namespace Ludus.Tests;

public sealed class CoverFilesTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly CoverFiles _files;

    public CoverFilesTests() => _files = new CoverFiles(_temp.Path("covers"), () => _temp.Path("Steam"));

    public void Dispose() => _temp.Dispose();

    private byte[] Read(string file) => File.ReadAllBytes(_files.PathOf(file));

    [Theory]
    [InlineData(@"Steam\appcache\librarycache\292030\header.jpg")]
    [InlineData(@"Steam\appcache\librarycache\292030\0a1b2c\library_header.jpg")]
    public void Both_names_of_the_local_copy_are_found_and_copied(string source)
    {
        var path = _temp.Write(source, Images.Jpeg(1));

        var file = _files.CopyFromSteam(7, "292030");
        File.Delete(path);

        Assert.Equal("7.jpg", file);
        Assert.Equal(Images.Jpeg(1), Read("7.jpg"));
    }

    [Fact]
    public void Without_a_local_copy_there_is_none()
    {
        Assert.Null(_files.CopyFromSteam(7, "292030"));
        Assert.Null(new CoverFiles(_temp.Path("covers"), () => null).CopyFromSteam(7, "292030"));
    }

    [Fact]
    public void The_extension_follows_the_content_and_the_other_one_is_removed()
    {
        Assert.Equal("7.jpg", _files.Save(7, Images.Jpeg()));
        Assert.Equal("7.png", _files.Save(7, Images.Png()));

        Assert.Equal(["7.png"], Directory.GetFiles(_temp.Path("covers")).Select(Path.GetFileName));
    }

    [Fact]
    public void A_new_cover_replaces_the_old_one()
    {
        _files.Save(7, Images.Jpeg(1));
        _files.Save(7, Images.Jpeg(2));

        Assert.Equal(Images.Jpeg(2), Read("7.jpg"));
    }

    [Fact]
    public void What_is_not_a_small_enough_image_is_not_saved()
    {
        var huge = new byte[10 * 1024 * 1024 + 1];
        Images.Jpeg().CopyTo(huge, 0);

        Assert.Null(_files.Save(7, "<html>Sign in to the network</html>"u8.ToArray()));
        Assert.Null(_files.Save(7, []));
        Assert.Null(_files.Save(7, huge));
        Assert.Null(_files.Import(7, _temp.Write("huge.jpg", huge)));
        Assert.False(File.Exists(_files.PathOf("7.jpg")));
    }

    [Fact]
    public void An_image_chosen_by_the_user_is_copied()
    {
        var source = _temp.Write("mine.png", Images.Png(3));

        Assert.Equal("7.png", _files.Import(7, source));
        File.Delete(source);
        Assert.Equal(Images.Png(3), Read("7.png"));
        Assert.Null(_files.Import(7, source));
    }

    [Fact]
    public void Delete_removes_the_copy_and_tolerates_a_missing_one()
    {
        _files.Save(7, Images.Jpeg());

        _files.Delete("7.jpg");
        _files.Delete("7.jpg");

        Assert.False(File.Exists(_files.PathOf("7.jpg")));
    }
}
