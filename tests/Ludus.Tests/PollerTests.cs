using Ludus.App.Controllers;

namespace Ludus.Tests;

public class PollerTests
{
    [Fact]
    public async Task It_repeats_until_there_is_nothing_left_to_do()
    {
        var runs = 0;
        await Poller.Run(TimeSpan.FromMilliseconds(5), () => ++runs < 3, e => Assert.Fail(e.Message));
        Assert.Equal(3, runs);
    }

    [Fact]
    public async Task An_error_is_logged_and_ends_it()
    {
        List<Exception> errors = [];
        await Poller.Run(TimeSpan.FromMilliseconds(5), () => throw new InvalidOperationException(), errors.Add);
        Assert.IsType<InvalidOperationException>(Assert.Single(errors));
    }
}
