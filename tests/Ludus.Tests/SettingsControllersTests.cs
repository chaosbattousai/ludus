using Ludus.App;
using Ludus.App.Controllers;
using Ludus.Data;
using Ludus.Domain;
using Microsoft.Win32;

namespace Ludus.Tests;

public sealed class SettingsControllersTests : IDisposable
{
    private readonly TempDatabase _temp = new();
    private readonly string _key = @"Software\Ludus.Tests." + Guid.NewGuid().ToString("N");
    private readonly SettingsRepository _settings;
    private readonly PinRepository _pins;
    private readonly NsfwLock _lock;
    private readonly StartupRegistration _startup;
    private readonly GeneralController _general;
    private readonly PinController _pin;
    private readonly MetersController _meters;
    private readonly TagRepository _tags;
    private readonly GameRepository _games;
    private readonly TagsController _tagsController;
    private bool _unlocked;
    private int _changes;

    public SettingsControllersTests()
    {
        _settings = new SettingsRepository(_temp.Database);
        _pins = new PinRepository(_temp.Database);
        _lock = new NsfwLock(_pins, _settings, TimeProvider.System);
        _startup = new StartupRegistration(@"C:\Program Files\Game Drawer\Ludus.App.exe", _key);
        _general = new GeneralController(_settings, _lock, _startup, []);
        _general.Changed += () => _changes++;
        _pin = new PinController(_lock);
        _meters = new MetersController(new MeterRepository(_temp.Database));
        _meters.Changed += () => _changes++;
        _tags = new TagRepository(_temp.Database);
        _games = new GameRepository(_temp.Database);
        _tagsController = new TagsController(_tags, _games, _settings, () => _unlocked);
        _tagsController.Changed += () => _changes++;
    }

    public void Dispose()
    {
        _temp.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_key, throwOnMissingSubKey: false);
    }

    private string? StartValue()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_key);
        return key?.GetValue("Ludus") as string;
    }

    private string[] Codes => [.. _meters.List().Select(m => m.Code)];

    private Tag Coded(string code) => _tags.List().Single(t => t.Code == code);

    private long[] Listed => [.. _tagsController.List().Select(t => t.Id)];

    [Fact]
    public void A_new_tag_is_saved_with_its_name_trimmed_and_what_feeds_it()
    {
        Assert.Null(_tagsController.Save(null, "  Mine  ", [7, 9]));
        var saved = _tags.List().Single(t => t.Code is null);
        Assert.Equal("Mine", saved.Name);
        Assert.Equal([7, 9], saved.SteamTagIds);
        Assert.Contains(saved.Id, Listed);
        Assert.Equal(1, _changes);
    }

    [Theory]
    [InlineData("   ", "Falta el nombre.")]
    [InlineData(" acción ", "Esa etiqueta ya está.")]
    public void An_empty_or_repeated_tag_is_refused(string name, string message)
    {
        var before = _tags.List().Count;
        Assert.Equal(message, _tagsController.Save(null, name, []));
        Assert.Equal(before, _tags.List().Count);
        Assert.Equal(0, _changes);
    }

    [Fact]
    public void A_tag_of_the_program_saved_with_its_title_keeps_following_the_language()
    {
        var action = Coded("action");
        Assert.Null(_tagsController.Save(action.Id, " " + action.Title + " ", [1]));
        var saved = Coded("action");
        Assert.Equal((action.Id, ""), (saved.Id, saved.Name));
        Assert.Equal([1], saved.SteamTagIds);
        Assert.Equal(1, _changes);
    }

    [Fact]
    public void A_tag_of_the_program_with_another_name_keeps_its_code()
    {
        var action = Coded("action");
        Assert.Null(_tagsController.Save(action.Id, "Punches", action.SteamTagIds));
        Assert.Equal((action.Id, "Punches"), (Coded("action").Id, Coded("action").Name));
        Assert.Null(_tagsController.Save(action.Id, "Punches", action.SteamTagIds));
        Assert.Equal("Punches", Coded("action").Name);
    }

    [Fact]
    public void Deleting_a_tag_takes_it_off_the_games()
    {
        var game = _games.Add(Make.ManualGame(0, "Alpha"));
        _tagsController.Save(null, "Mine", []);
        var id = _tags.List().Single(t => t.Code is null).Id;
        _tags.Decide(new TagDecision(game, id, true));
        _tagsController.Delete(id);
        Assert.Null(_tags.Get(id));
        Assert.Empty(_tags.Decisions());
        Assert.Equal(2, _changes);
    }

    [Fact]
    public void Locked_the_own_tag_of_a_NSFW_game_is_not_listed()
    {
        var game = _games.Add(Make.ManualGame(0, "Secret", nsfw: true));
        _tagsController.Save(null, "Mine", []);
        var id = _tags.List().Single(t => t.Code is null).Id;
        _tags.Decide(new TagDecision(game, id, true));
        Assert.DoesNotContain(id, Listed);
        _unlocked = true;
        Assert.Contains(id, Listed);
    }

    [Fact]
    public void Locked_a_tag_that_the_limit_of_Steam_leaves_only_to_NSFW_games_is_not_listed()
    {
        var secret = _games.Add(Make.ManualGame(0, "Secret", nsfw: true));
        var plain = _games.Add(Make.ManualGame(0, "Plain"));
        _tagsController.Save(null, "Mine", [5]);
        var id = _tags.List().Single(t => t.Code is null).Id;
        _tags.SaveSteamTags(new GameSteamTags(secret, new DateTime(2026, 1, 1), [5]));
        _tags.SaveSteamTags(new GameSteamTags(plain, new DateTime(2026, 1, 1), [6, 5]));
        Assert.Contains(id, Listed);
        _settings.Save(_settings.Get() with { SteamTagLimit = 1 });
        Assert.DoesNotContain(id, Listed);
    }

    [Fact]
    public void The_tags_of_Steam_are_in_the_language_in_use_by_name()
    {
        Assert.Empty(_tagsController.SteamTags());
        _tags.SaveSteamTags("spanish", [new SteamTag(1, "Zeta"), new SteamTag(2, "alfa")]);
        _tags.SaveSteamTags("english", [new SteamTag(3, "Other")]);
        Assert.Equal(["alfa", "Zeta"], _tagsController.SteamTags().Select(t => t.Name));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(21)]
    public void A_limit_of_tags_out_of_range_is_not_saved(int limit)
    {
        Assert.Equal("Etiquetas por juego: entre 1 y 20.", _general.Save(_general.Get() with { SteamTagLimit = limit }));
        Assert.Equal(10, _settings.Get().SteamTagLimit);
    }

    [Fact]
    public void Meters_are_hidden_and_shown()
    {
        var fps = _meters.List().Single(m => m.Code == "fps");
        _meters.SetEnabled(fps.Id, false);
        Assert.False(_meters.List().Single(m => m.Code == "fps").IsEnabled);
        _meters.SetEnabled(fps.Id, true);
        Assert.True(_meters.List().Single(m => m.Code == "fps").IsEnabled);
        Assert.Equal(2, _changes);
    }

    [Fact]
    public void Meters_move_one_place_and_the_positions_have_no_gaps()
    {
        long Id(string code) => _meters.List().Single(m => m.Code == code).Id;
        _meters.Move(Id("fps"), -1);
        Assert.Equal(["cpu", "gpu", "fps", "ram"], Codes);
        _meters.Move(Id("cpu"), 1);
        Assert.Equal(["gpu", "cpu", "fps", "ram"], Codes);
        _meters.Move(Id("gpu"), -1);
        _meters.Move(Id("ram"), 1);
        Assert.Equal(["gpu", "cpu", "fps", "ram"], Codes);
        Assert.Equal([1, 2, 3, 4], _meters.List().Select(m => m.Position));
    }

    [Fact]
    public void Good_values_are_saved_and_announced()
    {
        Assert.Null(_general.Save(_general.Get() with { Columns = 4, MonitorId = "m" }));
        Assert.Equal((4, "m"), (_settings.Get().Columns, _settings.Get().MonitorId));
        Assert.Equal(1, _changes);
    }

    [Theory]
    [InlineData("off", "fallback", "fallback", "off")]
    [InlineData("off", "fallback", "other", "other")]
    [InlineData("on", "on", "other", "other")]
    [InlineData(null, "fallback", "fallback", null)]
    public void A_monitor_that_is_off_is_not_forgotten_unless_another_is_chosen(string? saved, string shown, string selected, string? expected) =>
        Assert.Equal(expected, GeneralController.ChoiceToSave(saved, shown, selected));

    [Fact]
    public void Values_out_of_range_are_not_saved_and_show_the_range()
    {
        Assert.Equal("Columnas: entre 2 y 5.", _general.Save(_general.Get() with { Columns = 6, MeterIntervalSeconds = 9 }));
        Assert.Equal(_settings.GetDefaults(), _settings.Get());
        Assert.Equal(0, _changes);
    }

    [Fact]
    public void Restoring_the_defaults_keeps_the_pin()
    {
        _lock.Create("1234", "1234");
        _general.Save(_general.Get() with { Columns = 5, MaxPinAttempts = 9 });
        Assert.Null(_general.Restore());
        Assert.Equal(_settings.GetDefaults(), _settings.Get());
        Assert.NotNull(_pins.Get());
    }

    [Fact]
    public void Attempts_and_wait_need_the_open_lock_once_there_is_a_pin()
    {
        Assert.Null(_general.Save(_general.Get() with { MaxPinAttempts = 4 }));
        _lock.Create("1234", "1234");
        _lock.Close();
        const string message = "Primero escribe el PIN.";
        Assert.Equal(message, _general.Save(_general.Get() with { MaxPinAttempts = 10 }));
        Assert.Equal(message, _general.Save(_general.Get() with { PinWaitSeconds = 30 }));
        Assert.Equal(message, _general.Restore());
        Assert.Equal(4, _settings.Get().MaxPinAttempts);
        Assert.Null(_general.Save(_general.Get() with { Columns = 2 }));
        _lock.Open("1234");
        Assert.Null(_general.Save(_general.Get() with { MaxPinAttempts = 10 }));
    }

    [Fact]
    public void Starting_with_windows_is_written_and_removed()
    {
        _general.Save(_general.Get() with { StartWithWindows = true });
        Assert.Equal("\"C:\\Program Files\\Game Drawer\\Ludus.App.exe\"", StartValue());
        _general.Save(_general.Get() with { StartWithWindows = false });
        Assert.Null(StartValue());
    }

    [Fact]
    public void At_start_the_key_is_corrected_to_match_the_settings()
    {
        _general.Save(_general.Get() with { StartWithWindows = true });
        new StartupRegistration(@"D:\Moved\Ludus.App.exe", _key).Apply(true);
        Assert.Equal("\"D:\\Moved\\Ludus.App.exe\"", StartValue());
        _startup.Apply(false);
        Assert.Null(StartValue());
        _startup.Apply(false);
    }

    [Fact]
    public void Each_pin_result_has_its_message()
    {
        Assert.Equal("De 4 a 8 dígitos", _pin.Create("12", "12"));
        Assert.Equal("No coinciden", _pin.Create("1234", "1235"));
        Assert.Null(_pin.Create("1234", "1234"));
        Assert.True(_pin.HasPin);
        Assert.Equal("PIN incorrecto", _pin.Change("0000", "5678", "5678"));
        Assert.Equal("No coinciden", _pin.Change("1234", "5678", "5679"));
        Assert.Null(_pin.Change("1234", "5678", "5678"));
        _pin.Lock();
        Assert.False(_pin.IsOpen);
        Assert.Equal("PIN incorrecto", _pin.Unlock("1234"));
        Assert.Null(_pin.Unlock("5678"));
        Assert.True(_pin.IsOpen);
        for (var i = 0; i < 4; i++) _pin.Remove("0000");
        Assert.Equal("Espera 60 s", _pin.Remove("0000"));
        Assert.True(_pin.HasPin);
    }

    [Fact]
    public void Removing_the_pin_needs_it_and_locks()
    {
        _pin.Create("1234", "1234");
        Assert.Null(_pin.Remove("1234"));
        Assert.False(_pin.HasPin);
        Assert.False(_pin.IsOpen);
    }

    [Fact]
    public void Resetting_deletes_the_pin_even_in_use_and_leaves_the_marks()
    {
        var games = new GameRepository(_temp.Database);
        games.Add(Make.ManualGame(0, "Secret", nsfw: true));
        _pin.Create("1234", "1234");
        PinReset.Run(_temp.Database);
        Assert.False(_pin.HasPin);
        Assert.True(games.List().Single().IsNsfw);
    }
}
