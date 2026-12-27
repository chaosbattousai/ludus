using Ludus.Domain;

namespace Ludus.Tests;

public class PlayTimeTests
{
    [Theory]
    [InlineData(0, "")]
    [InlineData(59, "")]
    [InlineData(60, "1 min")]
    [InlineData(3599, "59 min")]
    [InlineData(3600, "1 h")]
    [InlineData(7199, "1 h")]
    [InlineData(113 * 3600 + 27 * 60, "113 h")]
    [InlineData(1_234 * 3600, "1234 h")]
    public void Minutes_and_then_whole_hours(long seconds, string expected) => Assert.Equal(expected, PlayTime.Text(seconds));
}
