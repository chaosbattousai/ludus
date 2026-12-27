using System.Windows;
using System.Windows.Controls;
using Ludus.App.Controllers;
using Ludus.Domain;

namespace Ludus.App.Views.Settings;

public partial class TagsTab : UserControl, ILibraryTab
{
    private readonly TagsController _tags;

    // Also the ones that the search leaves out, and the ones whose name Steam has not given yet.
    private readonly HashSet<long> _checked = [];
    private IReadOnlyList<SteamTag> _steam = [];

    /// <summary>The tag that the form was filled with, or null for a new one.</summary>
    private Tag? _shown;

    // As they were drawn: the title of a tag changes with the language.
    private string _shownTitle = "";
    private IReadOnlyList<(long, string, string)> _stamps = [];
    private bool _reading;

    public TagsTab(TagsController tags)
    {
        InitializeComponent();
        _tags = tags;
    }

    private Tag? Selected => Rows.SelectedItem as Tag;

    public void Reload()
    {
        var steam = _tags.SteamTags();
        if (!steam.SequenceEqual(_steam))
        {
            _steam = steam;
            ShowSteam();
        }

        var tags = _tags.List();
        var stamps = tags.Select(t => (t.Id, t.Title, string.Join(',', t.SteamTagIds))).ToList();
        if (stamps.SequenceEqual(_stamps)) return;
        _stamps = stamps;
        var selected = tags.FirstOrDefault(t => t.Id == Selected?.Id);
        _reading = true;
        Rows.ItemsSource = tags;
        Rows.SelectedItem = selected;
        _reading = false;
        if (_shown is null) return;
        if (selected is null) ShowForm(null);
        else
        {
            // A name that nobody touched is read again: it may be in another language now.
            if (NameBox.Text == _shownTitle) NameBox.Text = selected.Title;
            (_shown, _shownTitle) = (selected, selected.Title);
        }
    }

    private void ShowForm(Tag? tag)
    {
        (_shown, _shownTitle) = (tag, tag?.Title ?? "");
        NameBox.Text = _shownTitle;
        _checked.Clear();
        _checked.UnionWith(tag?.SteamTagIds ?? []);
        EditButton.IsEnabled = DeleteButton.IsEnabled = tag is not null;
        ShowSteam();
    }

    /// <summary>The checked ones first. Not called when one is checked, so that no row moves under the pointer.</summary>
    private void ShowSteam() => SteamRows.ItemsSource = _steam
        .Where(t => t.Name.Contains(SearchBox.Text.Trim(), StringComparison.CurrentCultureIgnoreCase))
        .Select(t => new SteamRow(t, _checked))
        .OrderByDescending(r => r.IsChecked)
        .ToList();

    private void OnSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!_reading) ShowForm(Selected);
    }

    private void OnSearch(object sender, TextChangedEventArgs e) => ShowSteam();

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        if (!Save(null)) return;
        Rows.SelectedItem = null;
        ShowForm(null);
    }

    private void OnEdit(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } tag || !Save(tag.Id)) return;
        // As it was saved: without the spaces around.
        NameBox.Text = Selected?.Title ?? "";
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } tag || !Ask.ToDelete(this, tag.Title)) return;
        _tags.Delete(tag.Id);
        Reload();
    }

    private bool Save(long? id)
    {
        var error = _tags.Save(id, NameBox.Text, [.. _checked]);
        Ask.Tell(this, error);
        if (error is null) Reload();
        return error is null;
    }

    // A class, not a record: an equal row would leave the old mark on the screen.
    private sealed class SteamRow(SteamTag tag, HashSet<long> marked)
    {
        public string Name => tag.Name;

        public bool IsChecked
        {
            get => marked.Contains(tag.Id);
            set
            {
                if (value) marked.Add(tag.Id);
                else marked.Remove(tag.Id);
            }
        }
    }
}
