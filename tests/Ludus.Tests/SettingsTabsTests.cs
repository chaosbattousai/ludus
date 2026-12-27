using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Ludus.App;
using Ludus.App.Controllers;
using Ludus.App.Views.Settings;
using Ludus.Domain;
using Microsoft.Win32;

namespace Ludus.Tests;

/// <summary>Without showing the window: only what is put in it.</summary>
public class SettingsTabsTests
{
    private readonly FakeTags _tags = new(
        new Tag(1, "action", "", [19, 999]),
        new Tag(2, null, "Mine", []));
    private readonly FakeGames _games = new();
    private bool _unlocked = true;

    private TagsTab NewTagsTab(int steamTags = 3)
    {
        _tags.SaveSteamTags("spanish",
            [.. new SteamTag[] { new(21, "Aventura"), new(19, "Zombis"), new(30, "Cartas") }.Take(steamTags)]);
        var tab = new TagsTab(new TagsController(_tags, _games, new FakeSettings(), () => _unlocked));
        tab.Reload();
        return tab;
    }

    private static void Lay(UIElement element)
    {
        element.Measure(new Size(800, 500));
        element.Arrange(new Rect(0, 0, 800, 500));
        element.UpdateLayout();
    }

    private static IEnumerable<CheckBox> Boxes(DependencyObject from)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(from); i++)
        {
            var child = VisualTreeHelper.GetChild(from, i);
            if (child is CheckBox box) yield return box;
            else foreach (var found in Boxes(child)) yield return found;
        }
    }

    /// <summary>The rows on the screen, from top to bottom.</summary>
    private static List<CheckBox> Steam(TagsTab tab)
    {
        Lay(tab);
        // Recycled rows that are not in use stay in the tree.
        return [.. Boxes(tab.SteamRows).Where(b => tab.SteamRows.Items.Contains(b.DataContext))
            .OrderBy(b => tab.SteamRows.Items.IndexOf(b.DataContext))];
    }

    private static string[] Names(TagsTab tab) => [.. Steam(tab).Select(b => (string)b.Content)];

    private static void Check(TagsTab tab, string name) => Steam(tab).Single(b => (string)b.Content == name).IsChecked = true;

    private static void Press(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static void Select(TagsTab tab, long id) => tab.Rows.SelectedItem = tab.Rows.Items.Cast<Tag>().Single(t => t.Id == id);

    [Fact]
    public void What_was_checked_before_a_search_is_saved_with_what_has_no_name_yet() => OnScreenThread.Run(() =>
    {
        var tab = NewTagsTab();
        Select(tab, 1);
        Assert.Equal("Acción", tab.NameBox.Text);
        Assert.Equal(["Zombis", "Aventura", "Cartas"], Names(tab));
        Check(tab, "Cartas");
        Assert.Equal(["Zombis", "Aventura", "Cartas"], Names(tab));
        tab.SearchBox.Text = "avent";
        Assert.Equal(["Aventura"], Names(tab));
        Check(tab, "Aventura");
        Press(tab.EditButton);
        Assert.Equal([19L, 21, 30, 999], _tags.Get(1)!.SteamTagIds.Order());
        Assert.Equal("", _tags.Get(1)!.Name);
        tab.SearchBox.Text = "";
        Assert.Equal(["Aventura", "Cartas", "Zombis"], Names(tab));
        Assert.All(Steam(tab), b => Assert.True(b.IsChecked));
    });

    [Fact]
    public void Adding_saves_what_is_written_and_empties_the_form() => OnScreenThread.Run(() =>
    {
        var tab = NewTagsTab();
        Assert.False(tab.EditButton.IsEnabled);
        Assert.False(tab.DeleteButton.IsEnabled);
        tab.NameBox.Text = "New";
        Check(tab, "Cartas");
        Press(tab.AddButton);
        var saved = _tags.List().Single(t => t.Name == "New");
        Assert.Equal([30L], saved.SteamTagIds);
        Assert.Equal("", tab.NameBox.Text);
        Assert.Null(tab.Rows.SelectedItem);
        Assert.All(Steam(tab), b => Assert.False(b.IsChecked));
        Assert.Contains(saved.Id, tab.Rows.Items.Cast<Tag>().Select(t => t.Id));
    });

    [Fact]
    public void Reading_again_the_same_list_keeps_what_is_typed_and_checked() => OnScreenThread.Run(() =>
    {
        var tab = NewTagsTab();
        Select(tab, 2);
        tab.NameBox.Text = "Half wr";
        Check(tab, "Cartas");
        tab.Reload();
        Assert.Equal("Half wr", tab.NameBox.Text);
        Assert.Equal(2, ((Tag)tab.Rows.SelectedItem).Id);
        Assert.True(Steam(tab).Single(b => (string)b.Content == "Cartas").IsChecked);

        // One more from the drawer changes the list, not the tag in the form.
        _tags.Add(new Tag(0, null, "Other", []));
        tab.Reload();
        Assert.Equal(3, tab.Rows.Items.Count);
        Assert.Equal("Half wr", tab.NameBox.Text);
        Assert.Equal(2, ((Tag)tab.Rows.SelectedItem).Id);
        Assert.True(Steam(tab).Single(b => (string)b.Content == "Cartas").IsChecked);
    });

    [Fact]
    public void The_names_of_Steam_that_arrive_later_are_shown_when_the_tab_is_read_again() => OnScreenThread.Run(() =>
    {
        var tab = NewTagsTab(steamTags: 0);
        Select(tab, 1);
        Assert.Empty(tab.SteamRows.Items);
        _tags.SaveSteamTags("spanish", [new SteamTag(21, "Aventura"), new SteamTag(19, "Zombis")]);
        tab.Reload();
        Assert.Equal(["Zombis", "Aventura"], Names(tab));
    });

    [Fact]
    public void A_tag_that_gets_hidden_leaves_the_form_empty_and_comes_back_with_the_lock_open() => OnScreenThread.Run(() =>
    {
        _games.Add(Make.ManualGame(0, "Secret"));
        var tab = NewTagsTab();
        var game = _games.List().Single();
        _tags.Decide(new TagDecision(game.Id, 2, true));
        _unlocked = false;
        tab.Reload();
        Select(tab, 2);
        Check(tab, "Cartas");
        tab.SearchBox.Text = "";
        _games.Update(game with { IsNsfw = true });
        tab.Reload();
        Assert.Equal([1L], tab.Rows.Items.Cast<Tag>().Select(t => t.Id));
        Assert.Equal("", tab.NameBox.Text);
        Assert.False(tab.EditButton.IsEnabled);
        Assert.All(Steam(tab), b => Assert.False(b.IsChecked));
        _unlocked = true;
        tab.Reload();
        Assert.Contains(2L, tab.Rows.Items.Cast<Tag>().Select(t => t.Id));
    });

    [Fact]
    public void Only_the_tags_of_Steam_on_the_screen_are_built() => OnScreenThread.Run(() =>
    {
        _tags.SaveSteamTags("spanish", [.. Enumerable.Range(1, 446).Select(i => new SteamTag(i, "Tag " + i))]);
        var tab = new TagsTab(new TagsController(_tags, _games, new FakeSettings(), () => true));
        tab.Reload();
        Lay(tab);
        Assert.InRange(Boxes(tab.SteamRows).Count(), 1, 100);
    });

    [Fact]
    public void The_wheel_over_a_closed_list_moves_the_tab_and_not_what_is_chosen() => OnScreenThread.Run(() =>
    {
        var settings = new FakeSettings();
        var startup = new StartupRegistration(@"C:\Ludus\Ludus.exe", @"Software\Ludus.Tests." + Guid.NewGuid().ToString("N"));
        var tab = new GeneralTab(new GeneralController(settings, new NsfwLock(new FakePins(), settings, TimeProvider.System), startup, []));
        tab.Reload();
        tab.Measure(new Size(400, 200));
        tab.Arrange(new Rect(0, 0, 400, 200));
        tab.UpdateLayout();
        var wheel = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120) { RoutedEvent = UIElement.PreviewMouseWheelEvent };
        tab.ThemeBox.RaiseEvent(wheel);
        tab.UpdateLayout();
        Assert.True(wheel.Handled);
        Assert.True(((ScrollViewer)tab.Content).VerticalOffset > 0);
    });

    [Fact]
    public void The_tags_per_game_are_shown_and_saved() => OnScreenThread.Run(() =>
    {
        var settings = new FakeSettings();
        var key = @"Software\Ludus.Tests." + Guid.NewGuid().ToString("N");
        var startup = new StartupRegistration(@"C:\Ludus\Ludus.exe", key);
        var general = new GeneralController(settings, new NsfwLock(new FakePins(), settings, TimeProvider.System), startup, []);
        var tab = new GeneralTab(general);
        tab.Reload();
        Assert.Equal("10", tab.TagLimitBox.Text);
        tab.TagLimitBox.Text = "7";
        Press(tab.SaveButton);
        Assert.Equal(7, settings.Get().SteamTagLimit);
        Registry.CurrentUser.DeleteSubKeyTree(key, throwOnMissingSubKey: false);
    });
}
