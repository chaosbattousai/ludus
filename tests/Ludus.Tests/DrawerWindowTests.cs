using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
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
}
