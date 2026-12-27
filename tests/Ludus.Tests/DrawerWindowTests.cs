using System.Windows;
using Ludus.App.Controllers;
using Ludus.App.Views;

namespace Ludus.Tests;

/// <summary>Without showing the window: only what is put in it.</summary>
public class DrawerWindowTests
{
    private static readonly DrawerItem Item = new(Make.ManualGame(1, "Alpha"), "none", null);

    [Fact]
    public void Asking_for_the_PIN_closes_the_random_game() => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        window.ShowPick(Item, true);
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
        window.ShowPick(Item, true);
        Assert.Equal((Visibility.Collapsed, ""), (window.PinPanel.Visibility, window.PinBox.Password));
    });

    [Fact]
    public void Locking_leaves_nothing_of_the_random_game() => OnScreenThread.Run(() =>
    {
        var window = new DrawerWindow();
        window.ShowPick(Item, true);
        window.ShowNsfwState(false);
        Assert.Equal((Visibility.Collapsed, "", Visibility.Visible), (window.PickPanel.Visibility, window.PickName.Text, window.Scroller.Visibility));
    });
}
