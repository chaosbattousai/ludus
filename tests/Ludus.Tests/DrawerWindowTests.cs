using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Ludus.App.Controllers;
using Ludus.App.Views;
using Ludus.Domain;

namespace Ludus.Tests;

/// <summary>Without showing the window: only what is put in it.</summary>
public class DrawerWindowTests
{
    private static readonly DrawerItem Item = new(Make.ManualGame(1, "Alpha"), "none", null);

    [Fact]
    public void Asking_for_the_PIN_closes_the_random_game() => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        window.ShowPick(Item, [], true);
        Assert.Equal(Visibility.Visible, window.PickPanel.Visibility);
        window.AskPin(PinPrompt.Current);
        Assert.Equal((Visibility.Collapsed, Visibility.Visible, ""), (window.PickPanel.Visibility, window.PinPanel.Visibility, window.PickName.Text));
    });

    [Fact]
    public void A_random_game_closes_the_question_of_the_PIN_and_forgets_what_was_typed() => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        window.AskPin(PinPrompt.Current);
        window.PinBox.Password = "12";
        window.ShowPick(Item, [], true);
        Assert.Equal((Visibility.Collapsed, ""), (window.PinPanel.Visibility, window.PinBox.Password));
    });

    [Fact]
    public void Locking_leaves_nothing_of_the_random_game() => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        window.ShowPick(Item, [], true);
        window.ShowNsfwState(false);
        Assert.Equal((Visibility.Collapsed, "", Visibility.Visible), (window.PickPanel.Visibility, window.PickName.Text, window.Scroller.Visibility));
    });

    private static readonly PlayWeek Week = new(new DateTime(2026, 12, 21), [3600, 0, 0, 0, 0, 0, 7200], [new GameTime(Item.Game, 10800)]);

    [Fact]
    public void The_week_covers_the_list_until_it_is_closed_or_something_else_opens() => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        void AssertOpen(bool isOpen) => Assert.Equal(isOpen, window.WeekPanel.Visibility == Visibility.Visible && window.Scroller.Visibility == Visibility.Hidden);

        window.ShowPick(Item, [], true);
        window.ShowWeek(Week, new DateTime(2026, 12, 27), true, false);
        AssertOpen(true);
        Assert.Equal(Visibility.Collapsed, window.PickPanel.Visibility);
        Assert.True(window.CloseLast());
        AssertOpen(false);
        Assert.Equal(Visibility.Visible, window.Scroller.Visibility);

        window.ShowWeek(Week, new DateTime(2026, 12, 27), true, false);
        window.ShowPick(Item, [], true);
        Assert.Equal((Visibility.Collapsed, Visibility.Visible), (window.WeekPanel.Visibility, window.PickPanel.Visibility));
        window.ClosePick();

        window.ShowWeek(Week, new DateTime(2026, 12, 27), true, false);
        window.ShowNsfwState(false);
        AssertOpen(false);
        Assert.Empty(window.WeekPanel.GameRows.Items);
        Assert.Equal("", window.WeekPanel.TotalText.Text);
    });

    [Fact]
    public void The_week_says_its_days_its_total_and_whether_there_are_others() => OnScreenThread.Run(() =>
    {
        var view = new WeekView();
        view.Show(Week, new DateTime(2026, 12, 27), true, false);
        Assert.Equal(("21 dic – 27 dic", "3 h", true, false), (view.RangeText.Text, view.TotalText.Text, view.PreviousButton.IsEnabled, view.NextButton.IsEnabled));
        var bars = view.DayBars.Items.Cast<WeekView.Bar>().ToList();
        Assert.Equal(["lun", "mar", "mié", "jue", "vie", "sáb", "dom"], bars.Select(b => b.Label));
        Assert.Equal([1.0, 0, 2.0], [bars[0].Height / bars[0].Height, bars[1].Height, bars[6].Height / bars[0].Height]);
        Assert.Equal(["1 h", "", "2 h"], [bars[0].Time, bars[1].Time, bars[6].Time]);

        view.Show(new PlayWeek(new DateTime(2026, 12, 14), new long[7], []), new DateTime(2026, 12, 27), false, true);
        Assert.Equal(("Sin partidas", false, true), (view.TotalText.Text, view.PreviousButton.IsEnabled, view.NextButton.IsEnabled));
        Assert.All(view.DayBars.Items.Cast<WeekView.Bar>(), b => Assert.Equal(0, b.Height));
    });

    private static DrawerTools Tools(bool favorites, params DrawerTag[] tags) => new(favorites, false, GameOrder.Name, tags);

    private static string[] Names(DrawerWindow window) =>
        [.. window.FiltersRow.Children.OfType<ToggleButton>().Where(f => f.Visibility == Visibility.Visible).Select(f => AutomationProperties.GetName(f))];

    [Theory]
    [InlineData(1000, 4)]
    [InlineData(200, 4)]
    [InlineData(199, 3)]
    [InlineData(110, 1)]
    [InlineData(20, 0)]
    public void The_row_has_the_filters_that_fit_and_leaves_room_for_the_rest(double width, int expected) =>
        Assert.Equal(expected, FilterRow.CountFitting([50, 50, 50, 50], 40, width));

    [Fact]
    public void The_row_is_there_with_favorites_or_with_tags() => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        window.ShowTools(Tools(false));
        Assert.Equal(Visibility.Collapsed, window.FiltersRow.Visibility);
        window.ShowTools(Tools(false, new DrawerTag(1, "One", true), new DrawerTag(2, "Two", false)));
        Assert.Equal(Visibility.Visible, window.FiltersRow.Visibility);
        Assert.Equal(["Todos", "One", "Two", "Más"], Names(window));
        Assert.False(window.AllFilter.IsChecked);
        window.ShowTools(Tools(true, new DrawerTag(2, "Two", false)));
        Assert.Equal(["Todos", "Favoritos", "Two", "Más"], Names(window));
        Assert.True(window.AllFilter.IsChecked);
    });

    [Fact]
    public void An_active_tag_that_does_not_fit_is_told_by_the_button_of_the_rest() => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        DrawerTag[] tags = [.. Enumerable.Range(1, 30).Select(i => new DrawerTag(i, "A tag " + i, i == 30))];
        window.ShowTools(Tools(false, tags));
        Lay(window.FiltersRow, 600);
        Assert.InRange(window.FiltersRow.Fitting, 2, 20);
        Assert.True(window.MoreFilter.IsChecked);
        Assert.InRange(Left(window), 100, 600);

        window.ShowTools(Tools(false, new DrawerTag(1, "A tag", true)));
        Lay(window.FiltersRow, 600);
        Assert.False(window.MoreFilter.IsChecked);
        Assert.True(Left(window) < 0);

        static double Left(DrawerWindow w) => w.MoreFilter.TranslatePoint(default, w.FiltersRow).X;
    });

    private static void Lay(UIElement element, double width)
    {
        element.Measure(new Size(width, 40));
        element.Arrange(new Rect(0, 0, width, 40));
    }

    [Fact]
    public void The_random_game_has_its_tags() => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        window.ShowPick(Item, ["One", "Two"], true);
        Assert.Equal(("One · Two", Visibility.Visible), (window.PickTags.Text, window.PickTags.Visibility));
        window.ShowPick(Item, [], true);
        Assert.Equal(Visibility.Collapsed, window.PickTags.Visibility);
    });

    [Fact]
    public void The_hours_go_before_the_tags_of_the_random_game() => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        var played = Item with { Game = Item.Game with { PlaySeconds = 7200 } };
        window.ShowPick(played, ["One"], true);
        Assert.Equal("2 h · One", window.PickTags.Text);
        window.ShowPick(played, [], true);
        Assert.Equal(("2 h", Visibility.Visible), (window.PickTags.Text, window.PickTags.Visibility));
    });

    [Fact]
    public void A_cover_says_the_hours_and_the_last_session_that_are_known()
    {
        var today = new DateTime(2026, 12, 27);
        string Stats(long seconds, DateTime? last) =>
            new GameTile(Item with { Game = Item.Game with { PlaySeconds = seconds, LastPlayed = last } }, 100, today).Stats;

        Assert.Equal("", Stats(0, null));
        Assert.Equal("45 min", Stats(2700, null));
        Assert.Equal("ayer", Stats(0, today.AddHours(-1)));
        Assert.Equal("2 h · ayer", Stats(7200, today.AddHours(-1)));
    }

    [Theory]
    [InlineData(GameOrder.LastPlayed, "Última sesión")]
    [InlineData(GameOrder.Name, "Nombre")]
    [InlineData(GameOrder.PlayTime, "Horas jugadas")]
    public void The_button_of_the_order_says_the_one_in_use(GameOrder order, string text) => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        window.ShowTools(new DrawerTools(false, false, order, []));
        Assert.Equal(text, window.OrderText.Text);
    });

    [Fact]
    public void The_menu_of_the_order_asks_for_the_one_chosen() => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        List<GameOrder> asked = [];
        window.OrderRequested += asked.Add;
        foreach (var item in window.OrderButton.ContextMenu!.Items.OfType<MenuItem>()) item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal([GameOrder.LastPlayed, GameOrder.Name, GameOrder.PlayTime], asked);
    });

    [Theory]
    [InlineData("pin")]
    [InlineData("lock")]
    [InlineData("another")]
    public void The_background_of_the_random_game_goes_away_with_it(string how) => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        window.ShowPick(Item, ["One"], true);
        window.BackdropCover.ImageSource = window.PickCover.ImageSource = new DrawingImage();
        window.Backdrop.Visibility = Visibility.Visible;
        if (how == "pin") window.AskPin(PinPrompt.Current);
        else if (how == "lock") window.ShowNsfwState(false);
        else window.ShowPick(Item, [], true);
        Assert.Null(window.BackdropCover.ImageSource);
        Assert.Null(window.PickCover.ImageSource);
        Assert.Equal((Visibility.Collapsed, ""), (window.Backdrop.Visibility, window.PickTags.Text));
    });

    [Fact]
    public void Locking_and_the_random_game_forget_the_name_of_a_tag_being_written() => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        foreach (var leave in new Action[] { () => window.ShowNsfwState(false), () => window.ShowPick(Item, [], true), () => window.AskPin(PinPrompt.Current) })
        {
            window.AskTagName(Item.Game);
            Assert.Equal(Visibility.Visible, window.TagPanel.Visibility);
            (window.TagBox.Text, window.TagError.Text) = ("Secret", "Error");
            leave();
            Assert.Equal((Visibility.Collapsed, "", ""), (window.TagPanel.Visibility, window.TagBox.Text, window.TagError.Text));
        }
    });

    [Fact]
    public void The_menu_of_the_rest_is_new_each_time_and_belongs_to_nobody() => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        window.ShowTools(Tools(false, [.. Enumerable.Range(1, 30).Select(i => new DrawerTag(i, "Secret " + i, i == 30))]));
        Lay(window.FiltersRow, 600);
        var items = window.NewMoreMenu().Items.Cast<MenuItem>().ToList();
        Assert.Equal(30 - (window.FiltersRow.Fitting - 2), items.Count);
        Assert.Equal(("Secret 30", true), ((string)items[^1].Header, items[^1].IsChecked));

        window.Forget();
        window.ShowTools(Tools(false, new DrawerTag(1, "Plain", false)));
        Lay(window.FiltersRow, 600);
        Assert.Null(window.MoreFilter.ContextMenu);
        Assert.Empty(window.NewMoreMenu().Items);
        Assert.Equal(["Todos", "Plain", "Más"], Names(window));
    });

    private static string Image(TempFolder temp)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(46, 21, 96, 96, PixelFormats.Bgr32, null, new byte[46 * 21 * 4], 46 * 4)));
        var path = temp.Path("cover.png");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var file = File.Create(path);
        encoder.Save(file);
        return path;
    }

    /// <summary>Runs what the views left for later until the task ends.</summary>
    private static void Wait(Task task)
    {
        var frame = new DispatcherFrame();
        task.ContinueWith(_ => frame.Continue = false);
        Dispatcher.PushFrame(frame);
        task.GetAwaiter().GetResult();
    }

    private static void InWindowThread(Action test) => OnScreenThread.Run(() =>
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        test();
    });

    [Fact]
    public void The_cover_of_the_random_game_is_also_its_background_until_the_drawer_closes() => InWindowThread(() =>
    {
        using var temp = new TempFolder();
        var window = new DrawerWindow();
        window.ShowPick(Item, [], true);
        Wait(window.ShowPickCover(Item.Game, Image(temp)));
        Assert.NotNull(window.PickCover.ImageSource);
        Assert.NotNull(window.BackdropCover.ImageSource);
        Assert.Equal(Visibility.Visible, window.Backdrop.Visibility);
        window.Forget();
        Assert.Null(window.PickCover.ImageSource);
        Assert.Null(window.BackdropCover.ImageSource);
        Assert.Equal(Visibility.Collapsed, window.Backdrop.Visibility);
    });

    [Fact]
    public void A_cover_that_arrives_late_is_not_used() => InWindowThread(() =>
    {
        using var temp = new TempFolder();
        var window = new DrawerWindow();
        window.ShowPick(Item, [], true);
        var late = window.ShowPickCover(Item.Game, Image(temp));
        window.ShowPick(new DrawerItem(Make.ManualGame(2, "Beta"), "none", null), [], true);
        Wait(late);
        Assert.Null(window.PickCover.ImageSource);
        Assert.Equal(Visibility.Collapsed, window.Backdrop.Visibility);
        late = window.ShowPickCover(Make.ManualGame(2, "Beta"), Image(temp));
        window.ShowNsfwState(false);
        Wait(late);
        Assert.Null(window.BackdropCover.ImageSource);
    });

    [Fact]
    public void Escape_closes_the_name_of_a_tag_and_only_that() => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        window.AskTagName(Item.Game);
        Assert.True(window.CloseLast());
        Assert.Equal(Visibility.Collapsed, window.TagPanel.Visibility);
        Assert.False(window.CloseLast());
    });

    [Theory]
    [InlineData(Key.Enter, true, true)]
    [InlineData(Key.Enter, false, false)]
    [InlineData(Key.Tab, true, false)]
    public void Enter_held_down_does_nothing_in_the_random_game(Key key, bool isRepeat, bool isIgnored) =>
        Assert.Equal(isIgnored, DrawerWindow.IsHeldEnter(key, isRepeat));
}
