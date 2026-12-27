using Ludus.App.Interop;

namespace Ludus.Tests;

public class FullScreenTests
{
    private static readonly PixelRect Monitor = new(2560, -162, 3640, 1758);
    private static readonly PixelRect Video = Monitor;
    private static readonly PixelRect Maximized = new(2552, -122, 3648, 1766);
    private static readonly PixelRect Popup = new(2600, 100, 2900, 300);
    private static readonly PixelRect OnTheOther = new(0, 0, 2560, 1440);

    [Fact]
    public void A_window_over_the_whole_monitor_covers_it() => Assert.True(FullScreen.IsCovered([Video], Monitor));

    [Fact]
    public void Small_windows_and_those_of_another_monitor_do_not_matter() =>
        Assert.True(FullScreen.IsCovered([OnTheOther, Popup, Video], Monitor));

    [Fact]
    public void A_full_screen_window_behind_a_normal_one_does_not_cover_it() =>
        Assert.False(FullScreen.IsCovered([Maximized, Video], Monitor));

    [Fact]
    public void Without_a_full_screen_window_it_is_not_covered()
    {
        Assert.False(FullScreen.IsCovered([OnTheOther, Popup, Maximized], Monitor));
        Assert.False(FullScreen.IsCovered([], Monitor));
    }
}
