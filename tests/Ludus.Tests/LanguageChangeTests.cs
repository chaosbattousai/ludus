using System.Windows;
using System.Windows.Controls.Primitives;
using Ludus.App.Controllers;
using Ludus.App.Views.Settings;
using Ludus.Domain;

namespace Ludus.Tests;

/// <summary>The language is one for the whole program, so nothing else may run meanwhile.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class LanguageChange
{
    public const string Name = "Language change";
}

[Collection(LanguageChange.Name)]
public sealed class LanguageChangeTests : IDisposable
{
    private readonly FakeTags _tags = new(
        new Tag(1, "action", "", [19]),
        new Tag(2, "rpg", "Mis RPG", []));

    private TagsController NewController() => new(_tags, new FakeGames(), new FakeSettings(), () => true);

    public void Dispose() => TestLanguage.Speak("es");

    private static void Press(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private TagsTab NewTab(long selected)
    {
        var tab = new TagsTab(NewController());
        tab.Reload();
        tab.Rows.SelectedItem = tab.Rows.Items.Cast<Tag>().Single(t => t.Id == selected);
        return tab;
    }

    [Fact]
    public void A_tag_selected_before_a_change_of_language_keeps_following_it() => OnScreenThread.Run(() =>
    {
        var tab = NewTab(1);
        Assert.Equal("Acción", tab.NameBox.Text);
        TestLanguage.Speak("en");
        tab.Reload();
        Assert.Equal("Action", tab.NameBox.Text);
        Press(tab.EditButton);
        Assert.Equal("", _tags.Get(1)!.Name);
        TestLanguage.Speak("es");
        tab.Reload();
        Assert.Equal("Acción", tab.NameBox.Text);
    });

    [Fact]
    public void What_is_typed_stays_after_a_change_of_language() => OnScreenThread.Run(() =>
    {
        var tab = NewTab(1);
        tab.NameBox.Text = "Half wr";
        TestLanguage.Speak("en");
        tab.Reload();
        Assert.Equal("Half wr", tab.NameBox.Text);
    });

    [Fact]
    public void A_renamed_tag_with_the_name_of_the_program_again_follows_the_language()
    {
        Assert.Null(NewController().Save(2, "Rol", []));
        Assert.Equal("", _tags.Get(2)!.Name);
        TestLanguage.Speak("en");
        Assert.Equal("RPG", _tags.Get(2)!.Title);
    }
}
