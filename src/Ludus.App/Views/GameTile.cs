using System.ComponentModel;
using System.Windows.Media;
using Ludus.App.Controllers;
using Ludus.Domain;

namespace Ludus.App.Views;

/// <summary>What the drawer draws for one game; the cover arrives later.</summary>
public sealed class GameTile(DrawerItem item, double height, DateTime today) : INotifyPropertyChanged
{
    private ImageSource? _cover;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Game Game => item.Game;
    public string Name => item.Game.Name;

    /// <summary>The hours and the last session, or the one that is known.</summary>
    public string Stats { get; } = string.Join(" · ",
        new[] { PlayTime.Text(item.Game.PlaySeconds), LastSession.Text(item.Game.LastPlayed, today) }.Where(t => t.Length > 0));

    public string PlatformCode => item.PlatformCode;
    public string? CoverPath => item.CoverPath;
    public string MarkText => item.Game.IsNsfw ? Texts.Get("drawer.unmark_nsfw") : Texts.Get("drawer.mark_nsfw");
    public string FavoriteText => item.Game.IsFavorite ? Texts.Get("drawer.remove_favorite") : Texts.Get("drawer.add_favorite");
    public bool IsFavorite => item.Game.IsFavorite;
    public double Height => height;

    public ImageSource? Cover
    {
        get => _cover;
        set
        {
            _cover = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Cover)));
        }
    }
}
