using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using Ludus.App.Controllers;
using Ludus.App.Interop;
using Ludus.App.Views;
using Ludus.App.Views.Settings;
using Ludus.Data;
using Ludus.Data.Ea;
using Ludus.Data.Folders;
using Ludus.Data.Localization;
using Ludus.Data.Sensors;
using Ludus.Data.Steam;
using Ludus.Data.Ubisoft;
using Ludus.Data.Web;
using Ludus.Data.Xbox;
using Ludus.Domain;
using Microsoft.Win32;

namespace Ludus.App;

/// <summary>Builds the app and keeps a single copy of it running.</summary>
public partial class App : Application
{
    private static readonly string DataFolder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ludus");

    private readonly ErrorLog _log = new(Path.Combine(DataFolder, "app.log"));
    private IReadOnlyList<Language> _languages = [];
    private Mutex? _single;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _languages = new LanguageFiles(Path.Combine(DataFolder, "languages"), _log.Write).List();
        // Until the settings are read.
        Speak(null);
        Paint(null);
        if (e.Args.Contains(PinReset.Option))
        {
            ResetPin();
            return;
        }

        _single = new Mutex(false, @"Local\Ludus", out var isFirst);
        if (!isFirst)
        {
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherError;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex) _log.Write(ex);
        };
        TaskScheduler.UnobservedTaskException += (_, args) => _log.Write(args.Exception);

        try
        {
            Compose();
        }
        catch (Exception ex)
        {
            _log.Write(ex);
            MessageBox.Show(Texts.Get("app.start_failed"), Texts.Get("app.games"), MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private void ResetPin()
    {
        try
        {
            PinReset.Run(OpenDatabase());
            MessageBox.Show(Texts.Get("app.pin_removed"), Texts.Get("app.games"));
        }
        catch (Exception ex)
        {
            _log.Write(ex);
            MessageBox.Show(Texts.Get("app.pin_not_removed"), Texts.Get("app.games"), MessageBoxButton.OK, MessageBoxImage.Error);
        }

        Shutdown();
    }

    /// <param name="saved">The language that the user chose, or null to follow Windows.</param>
    private void Speak(string? saved) => Texts.Current.Use(
        Languages.Choose(_languages, saved, CultureInfo.CurrentUICulture.Name), _languages.First(l => l.Code == Languages.Fallback));

    /// <param name="saved">The theme that the user chose, or null to follow Windows.</param>
    private static void Paint(Theme? saved) => Palette.Use(Themes.Choose(saved, WindowsTheme.IsLight()));

    private static Database OpenDatabase() => new(Path.Combine(DataFolder, "drawer.db"));

    private void Compose()
    {
        var database = OpenDatabase();
        database.Migrate();
        var platforms = new PlatformRepository(database);
        var folders = new LibraryFolderRepository(database);
        var games = new GameRepository(database);
        var settings = new SettingsRepository(database);
        Speak(settings.Get().Language);
        Paint(settings.Get().Theme);
        // It may come from another thread.
        SystemEvents.UserPreferenceChanged += (_, change) =>
        {
            if (change.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color) Dispatcher.BeginInvoke(() => Paint(settings.Get().Theme));
        };
        var meters = new MeterRepository(database);
        var excluded = new ExcludedProgramRepository(database);
        var tags = new TagRepository(database);
        var sessions = new PlaySessionRepository(database);

        var rtss = new RtssReader();
        var fps = new FpsMeter(
            rtss.Read,
            Native.FrontProcess,
            () => GameFolders.For(games.List(), folders.List(), platforms.List()),
            () => (uint)Environment.TickCount);
        var reader = new SensorMeterReader(
            new SystemUsageSensor(), new HwinfoCpuSensor(HwinfoCpuSensor.DefaultKey, TimeProvider.System), new AmdGpuSensor(), fps);

        var bar = new BarWindow();
        var controller = new BarController(bar, reader, settings, meters, _log.Write);

        var covers = new CoverFiles(Path.Combine(DataFolder, "covers"), SteamPath);
        var links = new ImageLinkClient(new HttpClient(), CoverImage.ToPng);
        var store = new SteamStoreClient(new HttpClient());
        var sync = new LibrarySync(
            new LibraryService(
                [
                    new SteamScanner(SteamPath), new XboxScanner(XboxScanner.LocalDrives), new EaScanner(EaPrograms.InstallFolders),
                    new UbisoftScanner(UbisoftPrograms.Installs), new FolderScanner(excluded, TimeProvider.System)
                ],
                platforms, folders, games, settings),
            new CoverService(games, platforms, store, covers, settings, TimeProvider.System),
            new TagService(games, platforms, tags, store, new SteamTagClient(store), TimeProvider.System));
        var playClock = new AwakeClock();
        var playTime = new PlayTimeController(games, folders, platforms, new RunningPrograms(), playClock, _log.Write, excluded, TimeProvider.System, sessions);
        var nowPlaying = new NowPlayingController(bar, settings, games, covers.PathOf, playClock, _log.Write, SecondsThisWeek);
        long SecondsThisWeek(Game game)
        {
            var start = PlayWeek.StartOf(DateTime.Today, CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);
            return PlayWeek.Of(start, sessions.Between(start, start.AddDays(7)), [game]).Seconds;
        }

        void OnGamesObserved(IReadOnlyList<Game> running, DateTimeOffset now) =>
            Dispatcher.BeginInvoke(() => nowPlaying.Observe(running, now));
        playTime.GamesObserved += OnGamesObserved;
        var pins = new PinRepository(database);
        var launcher = new StoreClosingLauncher(
            new ShellGameLauncher(), settings, folders, platforms, new GameProcesses(), new StoreWindows(),
            new Dictionary<string, string> { [Platforms.Ea] = EaPrograms.WindowProgram, [Platforms.Ubisoft] = UbisoftPrograms.WindowProgram },
            TimeProvider.System, step => _ = Poller.Run(TimeSpan.FromMilliseconds(500), step, _log.Write), _log.Write);
        var drawer = new DrawerController(
            new DrawerWindow(), () => bar.Area, games, platforms, folders, settings, tags, sessions,
            new NsfwLock(pins, settings, TimeProvider.System), sync, launcher,
            covers.PathOf, TimeProvider.System, action => Dispatcher.BeginInvoke(action), _log.Write);
        drawer.OpenChanged += nowPlaying.SetDrawerOpen;
        drawer.LibraryChanged += nowPlaying.RefreshLibrary;
        bar.GamesRequested += drawer.Toggle;

        var about = AboutOfThis();
        var updates = new UpdateController(
            bar, new GitHubReleases(store), settings, about.Version,
            page => Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true })?.Dispose(),
            action => Dispatcher.BeginInvoke(action), _log.Write);
        var closing = new CancellationTokenSource();

        SettingsWindow? open = null;
        drawer.LibraryChanged += () => open?.ReloadLibrary();
        drawer.EditRequested += game =>
        {
            // A NSFW game reaches this form only from the open list, so its mark may be removed; no other one may.
            var editor = new GamesController(games, platforms, covers, links, () => game.IsNsfw, sync, _log.Write);
            editor.Changed += nowPlaying.RefreshLibrary;
            editor.Changed += bar.RefreshCustomCover;
            editor.Changed += () => open?.ReloadLibrary();
            new GameForm(editor, editor.Edit(game), game, closesWhenLeft: game.IsNsfw)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen, ShowInTaskbar = !game.IsNsfw
            }.Show();
        };

        var startup = new StartupRegistration(Environment.ProcessPath!);
        startup.Apply(settings.Get().StartWithWindows);
        bar.SettingsRequested += () =>
        {
            if (open is not null)
            {
                open.Activate();
                return;
            }

            // Its own lock: opening the list in the drawer does not open it here.
            var nsfwLock = new NsfwLock(pins, settings, TimeProvider.System);
            var meterSettings = new MetersController(meters);
            var general = new GeneralController(settings, nsfwLock, startup, _languages);
            general.Changed += () =>
            {
                var before = Texts.Get("language.steam");
                Speak(settings.Get().Language);
                // The names of the tags of Steam come with it.
                if (Texts.Get("language.steam") != before) drawer.Start();
            };
            general.Changed += () => Paint(settings.Get().Theme);
            meterSettings.Changed += controller.ApplySettings;
            general.Changed += controller.ApplySettings;
            general.Changed += nowPlaying.ApplySettings;
            general.Changed += () => _ = updates.ApplySettings();
            var gameSettings = new GamesController(games, platforms, covers, links, () => nsfwLock.IsOpen, sync, _log.Write);
            gameSettings.Changed += nowPlaying.RefreshLibrary;
            gameSettings.Changed += bar.RefreshCustomCover;
            var history = new PlaySessionsController(sessions, games, platforms, () => nsfwLock.IsOpen, TimeProvider.System);
            history.Changed += nowPlaying.RefreshLibrary;
            open = new SettingsWindow(
                gameSettings, history,
                new FoldersController(folders, platforms, sync, _log.Write),
                new ExclusionsController(excluded, sync, _log.Write),
                new TagsController(tags, games, settings, () => nsfwLock.IsOpen),
                new PlatformsController(platforms, games, sync, _log.Write),
                meterSettings, general, new PinController(nsfwLock));
            open.Closed += (_, _) => open = null;
            open.Show();
        };

        AboutWindow? aboutWindow = null;
        bar.AboutRequested += () =>
        {
            if (aboutWindow is not null)
            {
                aboutWindow.Activate();
                return;
            }

            aboutWindow = NewAbout(about);
            aboutWindow.Closed += (_, _) => aboutWindow = null;
            aboutWindow.Show();
        };

        bar.ExitRequested += bar.Close;
        // However it is closed, no process must stay behind without a window.
        bar.Closed += (_, _) =>
        {
            controller.Stop();
            closing.Cancel();
            playTime.GamesObserved -= OnGamesObserved;
            drawer.OpenChanged -= nowPlaying.SetDrawerOpen;
            drawer.LibraryChanged -= nowPlaying.RefreshLibrary;
            nowPlaying.Dispose();
            playTime.Stop();
            Shutdown();
        };
        controller.Start();
        drawer.Start();
        launcher.Resume(games.List());
        _ = Poller.Run(PlayTimeController.Interval, playTime.Look, _log.Write);
        _ = updates.Run(closing.Token);
    }

    private static AboutInfo AboutOfThis() => AboutInfo.Of(
        typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion,
        Environment.Version.ToString(), Environment.OSVersion.Version.ToString(3));

    private static AboutWindow NewAbout(AboutInfo about)
    {
        var program = typeof(App).Assembly;
        return new AboutWindow(
            about,
            program.GetCustomAttribute<AssemblyDescriptionAttribute>()!.Description,
            program.GetCustomAttribute<AssemblyCompanyAttribute>()!.Company);
    }

    private static string? SteamPath() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;

    /// <summary>The bar must outlive an error in one click.</summary>
    private void OnDispatcherError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log.Write(e.Exception);
        e.Handled = true;
    }
}
