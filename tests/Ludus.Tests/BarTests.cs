using System.Windows;
using Ludus.App;
using Ludus.App.Controllers;
using Ludus.App.Interop;
using Ludus.Domain;

namespace Ludus.Tests;

public class MeterFormatterTests
{
    private static readonly MeterValues All = new(56, 15, 49, 6, 49, 97);
    private static readonly Meter[] Meters = [new(1, "cpu", true, 1), new(2, "gpu", true, 2), new(3, "ram", true, 3), new(4, "fps", true, 4)];

    [Fact]
    public void Temperature_goes_before_usage()
    {
        Assert.Equal([("CPU", "56° | 15%"), ("GPU", "49° | 6%"), ("RAM", "49%"), ("FPS", "97")], MeterFormatter.Format(All, Meters));
    }

    [Fact]
    public void A_missing_value_is_left_out()
    {
        Assert.Equal([("CPU", "15%"), ("GPU", "49°")],
            MeterFormatter.Format(new MeterValues(null, 15, 49, null, null, null), Meters));
    }

    [Fact]
    public void Disabled_meters_are_left_out_and_the_position_gives_the_order()
    {
        Meter[] meters = [Meters[0] with { Position = 3 }, Meters[1] with { IsEnabled = false }, Meters[2], Meters[3] with { Position = 1 }];
        Assert.Equal(["FPS", "CPU", "RAM"], MeterFormatter.Format(All, meters).Select(m => m.Label));
    }
}

public class MonitorChoiceTests
{
    private static readonly MonitorInfo Main = new("main", "M27Q", true, new PixelRect(0, 0, 2560, 1440), 1);
    private static readonly MonitorInfo Side = new("side", "Quasad", false, new PixelRect(2560, -162, 3640, 1758), 1);

    [Fact]
    public void The_saved_monitor_wins() => Assert.Same(Main, MonitorChoice.Choose([Main, Side], "main"));

    [Theory]
    [InlineData(null)]
    [InlineData("unplugged")]
    public void Without_it_the_first_secondary_is_used(string? saved) => Assert.Same(Side, MonitorChoice.Choose([Main, Side], saved));

    [Fact]
    public void A_single_monitor_is_used() => Assert.Same(Main, MonitorChoice.Choose([Main], "side"));

    [Fact]
    public void No_monitor_gives_nothing() => Assert.Null(MonitorChoice.Choose([], "side"));
}

public class GameFoldersTests
{
    [Fact]
    public void Steam_games_live_in_common_and_the_store_itself_is_not_a_game()
    {
        LibraryFolder[] folders = [Make.Folder(1, @"C:\Steam\"), Make.Folder(2, @"X:\Off", enabled: false)];
        Assert.Equal([@"C:\Steam\steamapps\common"], GameFolders.For([], folders, [Make.Steam]));
    }

    [Fact]
    public void The_folders_of_xbox_hold_games() =>
        Assert.Equal([@"J:\XboxGames"], GameFolders.For([], [new(1, Make.Xbox.Id, @"J:\XboxGames", true, true)], [Make.Steam, Make.Xbox]));

    [Theory]
    [InlineData(@"C:\Program Files\WindowsApps\BeepJapan.inKONBINI_1.0.500.0_x64__h2va14as5wpxj\inKONBINI.exe", true)]
    [InlineData(@"j:\windowsapps\beepjapan.inkonbini_2.0.0.0_x64_WW_h2va14as5wpxj\Bin\inKONBINI.exe", true)]
    [InlineData(@"J:\XboxGames\inKONBINI\Content\inKONBINI.exe", true)]
    [InlineData(@"C:\Program Files\WindowsApps\Claude_20.3155.1.0_x64__pzs8sxrjxfjjc\app\Claude.exe", false)]
    [InlineData(@"C:\Program Files\WindowsApps\BeepJapan.inKONBINI_1.0.500.0_x64__other\a.exe", false)]
    [InlineData(@"C:\Program Files\WindowsApps\BeepJapan.inKONBINI", false)]
    [InlineData(@"C:\Windows\explorer.exe", false)]
    public void An_xbox_game_runs_from_the_folder_of_its_package(string program, bool isGame)
    {
        // Also when the user chose another program for it.
        var game = Make.SteamGame(1, "inKONBINI") with
        {
            PlatformId = Make.Xbox.Id, ExternalId = "BeepJapan.inKONBINI_h2va14as5wpxj", LaunchTarget = @"D:\Mods\loader.exe", IsTargetCustom = true
        };
        var folders = GameFolders.For([game], [new(1, Make.Xbox.Id, @"J:\XboxGames", true, true)], [Make.Steam, Make.Xbox]);
        Assert.Equal(isGame, GameFolders.Contain(folders, program));
    }

    [Fact]
    public void Games_by_hand_add_the_folder_of_their_program()
    {
        Game[] games =
        [
            Make.ManualGame(1, "Stray"), Make.ManualGame(2, "Web") with { LaunchTarget = "https://a.b/c" }, Make.SteamGame(3, "S"),
            Make.ManualGame(4, "Root") with { LaunchTarget = @"J:\game.exe" },
            Make.FolderGame(5, "Found", @"X:\Found\a.exe"), Make.FolderGame(6, "Moved", @"X:\Elsewhere\a.exe") with { IsTargetCustom = true }
        ];
        Assert.Equal([@"J:\Games\Stray", @"X:\Elsewhere"], GameFolders.For(games, [], [Make.Steam]));
    }
}

public sealed class ErrorLogTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "Ludus.Tests", Guid.NewGuid().ToString("N"), "app.log");

    public void Dispose() => Directory.Delete(Path.GetDirectoryName(_path)!, recursive: true);

    private static Exception Thrown(string message)
    {
        try { throw new InvalidOperationException(message, new IOException("inner secret")); }
        catch (InvalidOperationException ex) { return ex; }
    }

    [Fact]
    public void It_keeps_type_and_stack_but_not_the_message_that_may_name_a_game()
    {
        new ErrorLog(_path).Write(Thrown("secret game"));
        var text = File.ReadAllText(_path);
        Assert.Contains("InvalidOperationException", text);
        Assert.Contains("IOException", text);
        Assert.Contains(nameof(Thrown), text);
        Assert.DoesNotContain("secret", text);
    }

    [Fact]
    public void It_starts_again_at_the_size_limit()
    {
        var log = new ErrorLog(_path, maxBytes: 1000);
        for (var i = 0; i < 50; i++) log.Write(Thrown("x"));
        Assert.InRange(new FileInfo(_path).Length, 1, 2500);
    }

    [Fact]
    public void It_never_throws()
    {
        Directory.CreateDirectory(_path);
        new ErrorLog(_path).Write(Thrown("x"));
    }
}

public class BarControllerTests
{
    private sealed class FakeBar : IBarView
    {
        public event Action? GamesRequested { add { } remove { } }
        public event Action? SettingsRequested { add { } remove { } }
        public event Action? AboutRequested { add { } remove { } }
        public event Action? ExitRequested { add { } remove { } }
        public PixelRect Area => default;
        public List<IReadOnlyList<(string, string)>> Shown { get; } = [];
        public List<string?> Monitors { get; } = [];
        public void Show(string? monitorId) => Monitors.Add(monitorId);
        public void ShowMeters(IReadOnlyList<(string Label, string Text)> meters) => Shown.Add(meters);
    }

    private sealed class FakeReader(Func<MeterValues> read) : IMeterReader
    {
        public List<string[]> Asked { get; } = [];
        public MeterValues Read(IReadOnlySet<string> codes)
        {
            Asked.Add([.. codes.Order()]);
            return read();
        }
    }

    private sealed class FakeMeters : IMeterRepository
    {
        private readonly List<Meter> _meters = [new(1, "cpu", true, 1), new(2, "fps", true, 2)];
        public IReadOnlyList<Meter> List() => [.. _meters];
        public void Update(Meter meter) => _meters[_meters.FindIndex(m => m.Id == meter.Id)] = meter;
    }

    private readonly FakeBar _bar = new();
    private readonly FakeSettings _settings = new();
    private readonly FakeMeters _meters = new();
    private readonly List<Exception> _errors = [];

    private BarController Controller(FakeReader reader) => new(_bar, reader, _settings, _meters, _errors.Add);

    [Fact]
    public async Task Only_the_enabled_meters_are_read()
    {
        var reader = new FakeReader(() => new MeterValues(56, 15, null, null, null, 97));
        _meters.Update(new Meter(2, "fps", false, 2));
        await Controller(reader).ReadOnce();
        Assert.Equal(["cpu"], Assert.Single(reader.Asked));
        Assert.Equal([("CPU", "56° | 15%")], Assert.Single(_bar.Shown));
    }

    [Fact]
    public async Task New_settings_apply_without_restarting()
    {
        var controller = Controller(new FakeReader(() => new MeterValues(56, 15, null, null, null, 97)));
        controller.Start();
        _settings.Save(FakeSettings.Seed with { MonitorId = "other" });
        _meters.Update(new Meter(1, "cpu", false, 1));
        controller.ApplySettings();
        await controller.ReadOnce();
        controller.Stop();
        Assert.Equal([null, "other"], _bar.Monitors);
        Assert.Equal([("FPS", "97")], _bar.Shown[^1]);
    }

    [Fact]
    public async Task A_sensor_that_fails_is_logged_and_the_bar_goes_on()
    {
        await Controller(new FakeReader(() => throw new InvalidOperationException())).ReadOnce();
        Assert.Single(_errors);
        Assert.Empty(_bar.Shown);
    }
}
