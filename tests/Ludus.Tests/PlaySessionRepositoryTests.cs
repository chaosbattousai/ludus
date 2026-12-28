using Ludus.Data;
using Ludus.Domain;
using Microsoft.Data.Sqlite;

namespace Ludus.Tests;

public sealed class PlaySessionRepositoryTests : IDisposable
{
    private static readonly DateTime Start = new(2026, 12, 27, 20, 0, 0);
    private readonly TempDatabase _temp = new();
    private readonly PlaySessionRepository _sessions;
    private readonly GameRepository _games;
    private readonly long _game;

    public PlaySessionRepositoryTests()
    {
        _sessions = new PlaySessionRepository(_temp.Database);
        _games = new GameRepository(_temp.Database);
        _game = _games.Add(Make.ManualGame(0, "One") with { PlatformId = new PlatformRepository(_temp.Database).List().Single(p => p.Code == "none").Id });
    }

    public void Dispose() => _temp.Dispose();

    private PlaySession New(DateTime start, long seconds = 90) => new(0, _game, start, start.AddSeconds(seconds), seconds);

    [Fact]
    public void A_session_is_added_read_changed_and_deleted()
    {
        var id = _sessions.Add(New(Start));
        Assert.Equal(New(Start) with { Id = id }, _sessions.Get(id));
        var changed = new PlaySession(id, _game, Start.AddDays(-1), Start, 60);
        _sessions.Update(changed);
        Assert.Equal([changed], _sessions.List());
        _sessions.Delete(id);
        Assert.Null(_sessions.Get(id));
    }

    [Fact]
    public void Extending_adds_the_time_and_does_nothing_to_a_deleted_one()
    {
        var id = _sessions.Add(New(Start));
        _sessions.Extend(id, _game, Start.AddMinutes(5), 60);
        Assert.Equal((Start.AddMinutes(5), 150L), (_sessions.Get(id)!.EndedAt, _sessions.Get(id)!.Seconds));
        _sessions.Extend(id, _game, Start, 10);
        _sessions.Extend(id, _game + 1, Start, 10);
        Assert.Equal((Start.AddMinutes(5), 160L), (_sessions.Get(id)!.EndedAt, _sessions.Get(id)!.Seconds));
        _sessions.Delete(id);
        _sessions.Extend(id, _game, Start, 10);
        Assert.Empty(_sessions.List());
    }

    [Fact]
    public void A_week_has_the_ones_that_began_in_it()
    {
        foreach (var start in new[] { Start.AddTicks(-1), Start, Start.AddDays(7).AddTicks(-1), Start.AddDays(7) }) _sessions.Add(New(start));
        Assert.Equal([Start.AddDays(7).AddTicks(-1), Start], _sessions.Between(Start, Start.AddDays(7)).Select(s => s.StartedAt));
    }

    [Fact]
    public void The_sessions_go_with_their_game_and_need_one()
    {
        _sessions.Add(New(Start));
        _games.Delete(_game);
        Assert.Empty(_sessions.List());
        Assert.Throws<SqliteException>(() => _sessions.Add(New(Start)));
    }

    [Fact]
    public void The_new_settings_are_saved_and_restored()
    {
        var settings = new SettingsRepository(_temp.Database);
        settings.Save(settings.Get() with { SummarySeconds = 0, CheckUpdates = false });
        Assert.Equal((0, false), (settings.Get().SummarySeconds, settings.Get().CheckUpdates));
        Assert.Equal((15, true), (settings.GetDefaults().SummarySeconds, settings.GetDefaults().CheckUpdates));
    }
}
