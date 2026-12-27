using Ludus.Data.Steam;

namespace Ludus.Tests;

public class VdfReaderTests
{
    [Fact]
    public void Keys_come_in_lowercase_and_values_unescaped()
    {
        var pairs = VdfReader.Pairs("""
            "AppState"
            {
            	"StateFlags"		"4"
            	"path"		"J:\\SteamLibrary"
            	"name"		"A \"quoted\" name"
            	"empty"		""
            }
            """);

        Assert.Equal(
            [("stateflags", "4"), ("path", @"J:\SteamLibrary"), ("name", "A \"quoted\" name"), ("empty", "")],
            pairs);
    }

    [Theory]
    [InlineData("\"a\"\n{\n\"b\" \"{not a brace\"\n}", true)]
    [InlineData("\"a\"\n{\n\"b\" \"c\"\n", false)]
    [InlineData("\"a\"\n{\n}\n}", false)]
    [InlineData("\"a\"\n{\n\"b\" \"c\n}", false)]
    [InlineData("", false)]
    public void A_file_cut_short_is_told_apart(string text, bool complete) =>
        Assert.Equal(complete, VdfReader.IsComplete(text));
}
