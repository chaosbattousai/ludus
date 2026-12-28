using Ludus.Data;
using Ludus.Domain;
using Microsoft.Data.Sqlite;

namespace Ludus.Tests;

public sealed class RepositoryTests : IDisposable
{
    private readonly TempDatabase _temp = new();
    private readonly PlatformRepository _platforms;
    private readonly LibraryFolderRepository _folders;
    private readonly GameRepository _games;
    private readonly PinRepository _pins;

    public RepositoryTests()
    {
        _platforms = new PlatformRepository(_temp.Database);
        _folders = new LibraryFolderRepository(_temp.Database);
        _games = new GameRepository(_temp.Database);
        _pins = new PinRepository(_temp.Database);
    }

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Compact_mode_survives_reopening_and_restoring_defaults_clears_it()
    {
        var settings = new SettingsRepository(_temp.Database);
        Assert.False(settings.Get().NowPlayingCompact);
        settings.Save(settings.Get() with { NowPlayingCompact = true, Columns = 5 });
        _temp.Database.Migrate();
        var reopened = new SettingsRepository(_temp.Database);
        Assert.True(reopened.Get().NowPlayingCompact);
        Assert.Equal(5, reopened.Get().Columns);
        reopened.Save(reopened.GetDefaults());
        Assert.False(reopened.Get().NowPlayingCompact);
    }

    [Fact]
    public void An_interrupted_now_playing_upgrade_rolls_back_and_can_be_retried()
    {
        var db = _temp.Database;
        db.Execute("""
            UPDATE settings SET columns = 5;
            DELETE FROM schema_versions WHERE name = '012_now_playing.sql';
            ALTER TABLE settings DROP COLUMN now_playing_compact;
            ALTER TABLE setting_defaults DROP COLUMN now_playing_compact;
            CREATE TRIGGER interrupt_upgrade BEFORE INSERT ON schema_versions
                BEGIN SELECT RAISE(ABORT, 'simulated interruption'); END;
            """);
        Assert.Throws<SqliteException>(db.Migrate);
        db.Execute("DROP TRIGGER interrupt_upgrade");
        db.Migrate();
        var settings = new SettingsRepository(db);
        Assert.Equal(FakeSettings.Seed with { Columns = 5 }, settings.Get());
        Assert.Equal(FakeSettings.Seed, settings.GetDefaults());
    }

    private long Steam => _platforms.List().Single(p => p.Code == "steam").Id;

    private Game Full(long folderId) => new(0, Steam, folderId, "10", "Pokémon d'Or — 日本", true, "steam://rungameid/10", "-a \"b\"", "10.jpg",
        true, new DateTime(2026, 1, 2, 3, 4, 5).AddTicks(67), new DateTime(2026, 2, 3, 4, 5, 6), true, true, true, true, true, true, new DateTime(2026, 3, 4, 5, 6, 7)) { FolderName = "Pokemon d'Or", IsFavorite = true, PlaySeconds = 4_000_000_000 };

    private Game Bare(string name = "Bare") => new(0, Steam, null, null, name, false, "a.exe", null, null,
        false, null, null, false, false, false, false, false, false, null);

    [Fact]
    public void Migrating_twice_keeps_the_data()
    {
        _platforms.Add(new Platform(0, "custom-1", "Emuladores", true, false));
        _temp.Database.Migrate();
        Assert.Equal(6, _platforms.List().Count);
    }

    [Fact]
    public void The_seed_is_the_agreed_one()
    {
        Assert.Equal([("steam", "Steam", true, true), ("none", "", true, true), ("xbox", "Xbox", true, true), ("ea", "EA", true, true), ("ubisoft", "Ubisoft", true, true)],
            _platforms.List().Select(p => (p.Code, p.Name, p.IsEnabled, p.IsBuiltIn)));
        Assert.Equal([("cpu", true, 1), ("gpu", true, 2), ("ram", true, 3), ("fps", true, 4)],
            new MeterRepository(_temp.Database).List().Select(m => (m.Code, m.IsEnabled, m.Position)));
        var settings = new SettingsRepository(_temp.Database);
        Assert.Equal(FakeSettings.Seed, settings.Get());
        Assert.Equal(FakeSettings.Seed, settings.GetDefaults());
        Assert.Empty(_folders.List());
        Assert.Empty(_games.List());
        Assert.Null(_pins.Get());
    }

    [Fact]
    public void Platforms_make_the_round_trip()
    {
        var id = _platforms.Add(new Platform(0, "custom-1", "Emuladores", true, false));
        Assert.Equal(new Platform(id, "custom-1", "Emuladores", true, false), _platforms.Get(id));
        var changed = new Platform(id, "custom-1", "Consolas", false, false);
        _platforms.Update(changed);
        Assert.Equal(changed, _platforms.List().Last());
        _platforms.Delete(id);
        Assert.Null(_platforms.Get(id));
    }

    [Fact]
    public void Folders_make_the_round_trip()
    {
        var id = _folders.Add(new LibraryFolder(0, Steam, @"J:\Juegos ñ", true, true));
        Assert.Equal(new LibraryFolder(id, Steam, @"J:\Juegos ñ", true, true), _folders.Get(id));
        var changed = new LibraryFolder(id, Steam, @"X:\Otros", false, false);
        _folders.Update(changed);
        Assert.Equal(changed, Assert.Single(_folders.List()));
        _folders.Delete(id);
        Assert.Null(_folders.Get(id));
    }

    [Fact]
    public void A_folder_cannot_be_repeated() 
    {
        _folders.Add(new LibraryFolder(0, Steam, @"J:\Games", true, true));
        Assert.Throws<SqliteException>(() => _folders.Add(new LibraryFolder(0, Steam, @"j:\GAMES", true, false)));
    }

    [Fact]
    public async Task Changes_made_at_the_same_time_from_two_threads_are_all_kept()
    {
        var id = _games.Add(Bare());
        void Many(Func<Game, Game> change)
        {
            for (var i = 0; i < 100; i++) _games.Modify(id, change);
        }

        await Task.WhenAll(
            Task.Run(() => Many(g => g with { Name = g.Name + "n" })),
            Task.Run(() => Many(g => g with { LaunchTarget = g.LaunchTarget + "t" })));
        Assert.Equal(100, _games.Get(id)!.Name.Count(c => c == 'n'));
        Assert.EndsWith(new string('t', 100), _games.Get(id)!.LaunchTarget);
    }

    [Fact]
    public void Changing_a_missing_game_or_nothing_says_so()
    {
        Assert.False(_games.Modify(99, g => g with { Name = "x" }));
        Assert.False(_games.Modify(_games.Add(Bare()), g => g));
    }

    [Fact]
    public void Games_make_the_round_trip_with_every_field()
    {
        var folder = _folders.Add(new LibraryFolder(0, Steam, @"J:\A", true, true));
        var full = Full(folder);
        var fullId = _games.Add(full);
        var bareId = _games.Add(Bare());
        Assert.Equal(full with { Id = fullId }, _games.Get(fullId));
        Assert.Equal(Bare() with { Id = bareId }, _games.Get(bareId));

        _games.Update(full with { Id = bareId, ExternalId = "11" });
        _games.Update(Bare() with { Id = fullId });
        Assert.Equal([Bare() with { Id = fullId }, full with { Id = bareId, ExternalId = "11" }], _games.List());

        _games.Delete(fullId);
        Assert.Null(_games.Get(fullId));
        Assert.Single(_games.List());
    }

    [Fact]
    public void A_store_game_cannot_be_repeated_but_games_by_hand_can()
    {
        _games.Add(Bare() with { ExternalId = "10" });
        Assert.Throws<SqliteException>(() => _games.Add(Bare() with { ExternalId = "10" }));
        _games.Add(Bare());
        _games.Add(Bare());
        Assert.Equal(3, _games.List().Count);
    }

    [Fact]
    public void A_platform_with_games_cannot_be_deleted()
    {
        _games.Add(Bare());
        Assert.Throws<SqliteException>(() => _platforms.Delete(Steam));
    }

    [Fact]
    public void Deleting_a_folder_keeps_its_games()
    {
        var folder = _folders.Add(new LibraryFolder(0, Steam, @"J:\A", true, true));
        var id = _games.Add(Full(folder));
        _folders.Delete(folder);
        Assert.Equal(Full(folder) with { Id = id, LibraryFolderId = null }, _games.Get(id));
    }

    [Fact]
    public void Meters_and_settings_are_updated()
    {
        var meters = new MeterRepository(_temp.Database);
        var fps = meters.List()[3];
        meters.Update(fps with { IsEnabled = false, Position = 0 });
        Assert.Equal(fps with { IsEnabled = false, Position = 0 }, meters.List()[0]);

        var settings = new SettingsRepository(_temp.Database);
        var changed = new AppSettings(@"\\?\DISPLAY#HKC", 4, 5, true, 3, 90, false, false) { Language = "en", Theme = Theme.Light, Order = GameOrder.Name };
        settings.Save(changed);
        Assert.Equal(changed, settings.Get());
        Assert.Equal(FakeSettings.Seed, settings.GetDefaults());
    }

    [Theory]
    [InlineData(GameOrder.LastPlayed)]
    [InlineData(GameOrder.Name)]
    [InlineData(GameOrder.PlayTime)]
    public void Every_order_is_kept(GameOrder order)
    {
        var settings = new SettingsRepository(_temp.Database);
        settings.Save(settings.Get() with { Order = order });
        Assert.Equal(order, settings.Get().Order);
    }

    [Fact]
    public void A_favorite_is_kept()
    {
        var games = new GameRepository(_temp.Database);
        var id = games.Add(Make.ManualGame(0, "A") with { IsFavorite = true });
        Assert.True(games.Get(id)!.IsFavorite);
        games.Modify(id, g => g with { IsFavorite = false });
        Assert.False(games.Get(id)!.IsFavorite);
    }

    [Fact]
    public void Excluded_texts_are_seeded_and_make_the_round_trip()
    {
        var excluded = new ExcludedProgramRepository(_temp.Database);
        Assert.Equal(
            ["beservice", "cleanup", "crashhandler", "crashreport", "directx", "dotnet", "easyanticheat", "install", "launchhelper",
                "physx", "prereq", "redist", "setup", "touchup", "unarc", "unins", "windowsdesktop"],
            excluded.List().Select(e => e.Text));

        var id = excluded.Add(new ExcludedProgram(0, "Ñandú"));
        Assert.Equal(new ExcludedProgram(id, "Ñandú"), excluded.Get(id));
        excluded.Update(new ExcludedProgram(id, "editor"));
        Assert.Contains(new ExcludedProgram(id, "editor"), excluded.List());
        Assert.Throws<SqliteException>(() => excluded.Add(new ExcludedProgram(0, "EDITOR")));
        excluded.Delete(id);
        Assert.Null(excluded.Get(id));
    }

    [Fact]
    public void A_database_of_the_first_stage_keeps_its_data()
    {
        var folder = Path.Combine(Path.GetTempPath(), "Ludus.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var old = new Database(Path.Combine(folder, "drawer.db"));
            using (var script = new StreamReader(typeof(Database).Assembly.GetManifestResourceStream("Ludus.Data.Migrations.001_initial.sql")!))
            {
                old.Execute(script.ReadToEnd());
            }

            old.Execute(
                """
                INSERT INTO schema_versions VALUES ('001_initial.sql', '2026-12-26T12:00:00.0000000');
                INSERT INTO games VALUES (7, 1, NULL, '10', 'Sifu', 1, 'steam://rungameid/10', NULL, '7.jpg', 0, NULL, NULL, 1, 0, 1, 1, 1);
                UPDATE settings SET columns = 5;
                """);

            old.Migrate();

            Assert.Equal(
                new Game(7, 1, null, "10", "Sifu", true, "steam://rungameid/10", null, "7.jpg", false, null, null, true, false, true, true, true, false, null),
                Assert.Single(new GameRepository(old).List()));
            Assert.Equal(FakeSettings.Seed with { Columns = 5 }, new SettingsRepository(old).Get());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_database_of_the_second_stage_keeps_its_data_and_its_own_xbox()
    {
        var folder = Path.Combine(Path.GetTempPath(), "Ludus.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var old = new Database(Path.Combine(folder, "drawer.db"));
            foreach (var name in new[] { "001_initial.sql", "002_game_folders.sql" })
            {
                using var script = new StreamReader(typeof(Database).Assembly.GetManifestResourceStream($"Ludus.Data.Migrations.{name}")!);
                old.Execute(script.ReadToEnd());
                old.Execute("INSERT INTO schema_versions VALUES ($name, '2026-12-26T12:00:00.0000000')", ("$name", name));
            }

            old.Execute(
                """
                UPDATE platforms SET name = 'Mis juegos' WHERE code = 'none';
                INSERT INTO platforms VALUES (3, 'user-1', 'XBOX', 1, 0), (4, 'user-2', 'Ea', 1, 0), (5, 'user-3', 'UBISOFT', 1, 0);
                INSERT INTO games VALUES (7, 3, NULL, NULL, 'Mine', 1, 'C:\a.exe', NULL, NULL, 0, NULL, NULL, 1, 0, 0, 1, 0, 1, '2026-03-04T05:06:07.0000000');
                """);

            old.Migrate();

            Assert.Equal(
                new Game(7, 3, null, null, "Mine", true, @"C:\a.exe", null, null, false, null, null, true, false, false, true, false, true,
                    new DateTime(2026, 3, 4, 5, 6, 7)),
                Assert.Single(new GameRepository(old).List()));
            Assert.Equal("Mis juegos", new PlatformRepository(old).Get(2)!.Name);
            Assert.Equal([("user-1", "XBOX (2)"), ("user-2", "Ea (2)"), ("user-3", "UBISOFT (2)"), ("xbox", "Xbox"), ("ea", "EA"), ("ubisoft", "Ubisoft")],
                new PlatformRepository(old).List().Skip(2).Select(p => (p.Code, p.Name)));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void There_is_one_pin_at_most()
    {
        _pins.Save(new PinState([1, 2], [3], 600_000, 0, null));
        PinState second = new([4], [5, 6], 700_000, 2, new DateTime(2026, 1, 2, 3, 4, 5));
        _pins.Save(second);
        var stored = _pins.Get()!;
        Assert.Equal(second.Hash, stored.Hash);
        Assert.Equal(second.Salt, stored.Salt);
        Assert.Equal((700_000, 2, second.LockedUntil), (stored.Iterations, stored.FailedAttempts, stored.LockedUntil));
        Assert.Equal(1L, _temp.Database.Query("SELECT COUNT(*) FROM nsfw_lock", r => r.GetInt64(0)).Single());
        _pins.Delete();
        Assert.Null(_pins.Get());
    }
}
