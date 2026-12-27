using Ludus.App.Controllers;
using Ludus.Domain;

namespace Ludus.Tests;

public class FpsMeterTests
{
    private readonly List<RtssEntry> _entries = [new(7, @"C:\Steam\steamapps\common\Game\game.exe", 1000, 2000, 97)];
    private uint _front = 7;
    private int _lookups;

    private FpsMeter Meter() => new(() => _entries, () => _front, () => { _lookups++; return [@"C:\Steam\steamapps\common"]; }, () => 2100);

    [Fact]
    public void The_game_in_front_gives_its_rate() => Assert.Equal(97, Meter().Read());

    [Fact]
    public void The_folders_are_looked_up_only_when_another_program_comes_to_the_front()
    {
        var meter = Meter();
        meter.Read();
        meter.Read();
        Assert.Equal(1, _lookups);
        _front = 8;
        meter.Read();
        Assert.Equal(2, _lookups);
    }

    [Fact]
    public void Nothing_is_looked_up_when_nothing_draws()
    {
        _entries.Clear();
        Assert.Null(Meter().Read());
        Assert.Equal(0, _lookups);
    }
}
