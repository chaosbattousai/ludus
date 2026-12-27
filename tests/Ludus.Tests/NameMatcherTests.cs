using Ludus.Domain;

namespace Ludus.Tests;

public class NameMatcherTests
{
    [Theory]
    [InlineData("SunnyCafe", 0, "SunnyCafe summer party", "SunnyCafe summer party dolce")]
    [InlineData("God of War", 1, "God of War Ragnarök", "God of War")]
    [InlineData("God of War Ragnarok", 0, "God of War Ragnarök", "God of War")]
    [InlineData("STRAY™", 0, "Stray")]
    [InlineData("Marvel's Spider-Man", 0, "Marvels Spider Man")]
    [InlineData("Haste", null, "Hastened")]
    [InlineData("Haste", null)]
    [InlineData("™", null, "Stray")]
    public void Finds_the_same_name_or_the_first_that_starts_with_it(string name, int? expected, params string[] candidates)
    {
        Assert.Equal(expected, NameMatcher.BestIndex(name, candidates));
    }

    [Theory]
    [InlineData("F1® 25", "F1 25")]
    [InlineData("EA SPORTS FC™ 26", "EA SPORTS FC 26")]
    [InlineData("  The Sims ™ 4 © ", "The Sims 4")]
    [InlineData("Pokémon: d'Or", "Pokémon: d'Or")]
    [InlineData("\n\tF1® 25\r\n", "F1 25")]
    [InlineData("\n", "")]
    [InlineData("™", "")]
    public void The_signs_of_a_brand_are_left_out(string name, string expected) =>
        Assert.Equal(expected, NameMatcher.WithoutMarks(name));
}
