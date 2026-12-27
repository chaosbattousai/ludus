using Ludus.Domain;

namespace Ludus.Tests;

public class SettingsRulesTests
{
    private static readonly AppSettings Seed = FakeSettings.Seed;

    public static TheoryData<AppSettings, bool> Limits => new()
    {
        { Seed, true },
        { Seed with { Columns = 2 }, true }, { Seed with { Columns = 5 }, true },
        { Seed with { Columns = 1 }, false }, { Seed with { Columns = 6 }, false },
        { Seed with { MeterIntervalSeconds = 1 }, true }, { Seed with { MeterIntervalSeconds = 60 }, true },
        { Seed with { MeterIntervalSeconds = 0 }, false }, { Seed with { MeterIntervalSeconds = 61 }, false },
        { Seed with { MaxPinAttempts = 1 }, true }, { Seed with { MaxPinAttempts = 10 }, true },
        { Seed with { MaxPinAttempts = 0 }, false }, { Seed with { MaxPinAttempts = 11 }, false },
        { Seed with { PinWaitSeconds = 30 }, true }, { Seed with { PinWaitSeconds = 86400 }, true },
        { Seed with { PinWaitSeconds = 29 }, false }, { Seed with { PinWaitSeconds = 86401 }, false }
    };

    [Theory]
    [MemberData(nameof(Limits))]
    public void Values_outside_the_limits_are_rejected(AppSettings settings, bool isValid) =>
        Assert.Equal(isValid, SettingsRules.Validate(settings) is null);

    [Fact]
    public void The_message_names_the_range() =>
        Assert.Equal("Columnas: entre 2 y 5.", SettingsRules.Validate(Seed with { Columns = 9 }));

    [Fact]
    public void Only_the_pin_limits_need_the_pin()
    {
        Assert.False(SettingsRules.RequiresPin(Seed, Seed with { Columns = 4, MonitorId = "x", StartWithWindows = true, MeterIntervalSeconds = 9 }));
        Assert.True(SettingsRules.RequiresPin(Seed, Seed with { MaxPinAttempts = 6 }));
        Assert.True(SettingsRules.RequiresPin(Seed, Seed with { PinWaitSeconds = 30 }));
        Assert.True(SettingsRules.RequiresPin(Seed, Seed with { MarkAdult = false }));
        Assert.False(SettingsRules.RequiresPin(Seed with { MarkAdult = false }, Seed));
    }
}

public class TagLimitTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void The_tags_of_Steam_that_count_go_from_1_to_20(int limit, bool isValid) =>
        Assert.Equal(isValid, SettingsRules.Validate(FakeSettings.Seed with { SteamTagLimit = limit }) is null);
}

public class DeletionRulesTests
{
    [Fact]
    public void Platforms()
    {
        var custom = new Platform(3, "custom", "Emuladores", true, false);
        Assert.False(DeletionRules.CanDelete(Make.Steam, hasGames: false));
        Assert.False(DeletionRules.CanDelete(custom, hasGames: true));
        Assert.True(DeletionRules.CanDelete(custom, hasGames: false));
    }

    [Fact]
    public void Folders()
    {
        Assert.False(DeletionRules.CanDelete(Make.Folder(1, "J")));
        Assert.True(DeletionRules.CanDelete(Make.Folder(1, "J", detected: false)));
    }

    [Fact]
    public void Games()
    {
        Assert.False(DeletionRules.CanDelete(Make.SteamGame(1, "A")));
        Assert.True(DeletionRules.CanDelete(Make.SteamGame(1, "A", installed: false)));
        Assert.True(DeletionRules.CanDelete(Make.ManualGame(1, "A")));
    }
}
