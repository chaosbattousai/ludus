using Ludus.Domain;

namespace Ludus.Tests;

public class LastSessionTests
{
    private static readonly DateTime Today = new(2026, 12, 27);

    [Theory]
    [InlineData("2026-12-27T00:00:00", "hoy")]
    [InlineData("2026-12-26T23:59:00", "ayer")]
    [InlineData("2026-12-25T23:59:00", "hace 2 días")]
    [InlineData("2026-12-21T00:01:00", "hace 6 días")]
    [InlineData("2026-12-20T23:59:00", "20 dic")]
    [InlineData("2026-01-05T10:00:00", "5 ene")]
    [InlineData("2025-12-31T10:00:00", "dic 2025")]
    [InlineData("2027-03-01T10:00:00", "hoy")]
    public void Near_days_by_name_and_the_rest_by_date(string last, string expected) =>
        Assert.Equal(expected, LastSession.Text(DateTime.Parse(last, System.Globalization.CultureInfo.InvariantCulture), Today.AddMinutes(1)));

    [Fact]
    public void A_game_never_played_has_no_text() => Assert.Equal("", LastSession.Text(null, Today));
}
