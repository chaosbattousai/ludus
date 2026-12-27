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

    [Fact]
    public void The_blocks_of_a_path_come_with_only_their_own_pairs()
    {
        var blocks = VdfReader.Blocks("""
            "Root" { "k" "0" "List" { "a" { "K" "1" "deeper" { "k" "2" } "l" "3" } "b" { } "k" "4" } "Other" { "a" { "k" "5" } } }
            """, "root", "list");
        Assert.Equal(["a", "b"], blocks.Select(b => b.Name));
        Assert.Equal([("k", "1"), ("l", "3")], blocks[0].Values.Select(v => (v.Key, v.Value)));
        Assert.Empty(blocks[1].Values);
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
