using Ludus.Domain;

namespace Ludus.Tests;

/// <summary>Builds entities with defaults, so a test only names what matters to it.</summary>
internal static class Make
{
    public static readonly Platform Steam = new(1, "steam", "Steam", true, true);
    public static readonly Platform None = new(2, "none", "Sin plataforma", true, true);
    public static readonly Platform Xbox = new(3, "xbox", "Xbox", true, true);
    public static readonly Platform Ea = new(4, "ea", "EA", true, true);
    public static readonly Platform Ubisoft = new(5, "ubisoft", "Ubisoft", true, true);

    public static Game SteamGame(long id, string name, long? folder = 1, DateTime? played = null, bool installed = true,
        bool hidden = false, bool nsfw = false) =>
        new(id, Steam.Id, folder, id.ToString(), name, false, $"steam://rungameid/{id}", null, null, false, null, played,
            installed, hidden, nsfw, false, true, false, null);

    public static Game ManualGame(long id, string name, bool nsfw = false) =>
        new(id, None.Id, null, null, name, true, @"J:\Games\" + name + @"\game.exe", null, null, false, null, null,
            true, false, nsfw, true, false, false, null);

    /// <summary>A game found in a plain folder.</summary>
    public static Game FolderGame(long id, string name, string target, long? folder = 1) =>
        new(id, None.Id, folder, name.ToLowerInvariant(), name, false, target, null, null, false, null, null,
            true, false, false, false, true, false, new DateTime(2026, 6, 1));

    public static LibraryFolder Folder(long id, string path, bool enabled = true, bool detected = true) =>
        new(id, Steam.Id, path, enabled, detected);
}

internal sealed class FakeClock(DateTime start) : TimeProvider
{
    private DateTime _now = start;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    public override DateTimeOffset GetUtcNow() => new(_now, TimeSpan.Zero);
    public void Advance(TimeSpan span) => _now += span;
}

internal sealed class FakePins : IPinRepository
{
    public PinState? State { get; private set; }
    public PinState? Get() => State;
    public void Save(PinState state) => State = state;
    public void Delete() => State = null;
}

internal sealed class FakeSettings : ISettingsRepository
{
    public static readonly AppSettings Seed = new(null, 3, 2, false, 5, 60, true, true);
    private AppSettings _current = Seed;
    public AppSettings Get() => _current;
    public AppSettings GetDefaults() => Seed;
    public void Save(AppSettings settings) => _current = settings;
}
