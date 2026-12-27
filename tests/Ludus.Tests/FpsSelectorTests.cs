using Ludus.Domain;

namespace Ludus.Tests;

public class FpsSelectorTests
{
    private const uint Now = 100_000;
    private static readonly string[] Folders = [@"J:\Games", @"X:\SteamLibrary\steamapps\common\"];
    private static readonly RtssEntry Game = new(7, @"x:\steamlibrary\steamapps\COMMON\RDR2\RDR2.exe", Now - 1000, Now, 97);
    private static readonly RtssEntry Desktop = new(8, @"C:\Apps\Claude.exe", Now - 1000, Now, 60);

    private readonly FpsSelector _selector = new();

    private int? Select(RtssEntry[] entries, uint front, uint now = Now) => _selector.Select(entries, front, Folders, now);

    [Fact]
    public void The_game_in_front_gives_its_rate() => Assert.Equal(97, Select([Desktop, Game], 7));

    [Fact]
    public void The_rate_uses_the_measured_time() =>
        Assert.Equal(60, Select([Game with { From = Now - 500, Frames = 30 }], 7));

    [Fact]
    public void Desktop_apps_do_not_count() => Assert.Null(Select([Desktop, Game], 8));

    [Fact]
    public void A_game_still_counts_when_another_window_takes_the_front()
    {
        Select([Desktop, Game], 7);
        Assert.Equal(97, Select([Desktop, Game], 8));
    }

    [Fact]
    public void A_game_that_stops_drawing_is_forgotten()
    {
        Select([Game], 7);
        Assert.Equal(97, Select([Game], 8, Now + 1999));
        Assert.Null(Select([Game], 8, Now + 2000));
        Assert.Null(Select([Game], 8, Now));
    }

    [Fact]
    public void A_measure_without_time_gives_nothing() => Assert.Null(Select([Game with { From = Now }], 7));

    [Fact]
    public void A_folder_with_a_similar_name_is_not_the_same_folder() =>
        Assert.Null(Select([Game with { Path = @"J:\Games2\a.exe" }], 7));

    [Fact]
    public void The_tick_counter_may_wrap() =>
        Assert.Equal(97, Select([Game with { From = uint.MaxValue - 1100, To = uint.MaxValue - 100 }], 7, now: 50));
}
