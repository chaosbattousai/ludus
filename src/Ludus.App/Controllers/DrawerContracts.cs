using Ludus.App.Interop;
using Ludus.Domain;

namespace Ludus.App.Controllers;

public enum PinPrompt { Current, New, Repeat }

public record DrawerItem(Game Game, string PlatformCode, string? CoverPath);

/// <summary>What the drawer offers to find a game, apart from the search.</summary>
/// <param name="Tags">The ones of the games that can be shown, the most used first.</param>
public record DrawerTools(bool HasFavorites, bool OnlyFavorites, GameOrder Order, IReadOnlyList<DrawerTag> Tags)
{
    public virtual bool Equals(DrawerTools? other) =>
        other is not null && (HasFavorites, OnlyFavorites, Order) == (other.HasFavorites, other.OnlyFavorites, other.Order) && Tags.SequenceEqual(other.Tags);

    public override int GetHashCode() => HashCode.Combine(HasFavorites, OnlyFavorites, Order, Tags.Count);
}

/// <param name="IsOn">In the filters, that it is active; in the menu of a game, that the game has it.</param>
public record DrawerTag(long Id, string Title, bool IsOn);

public interface IDrawerView
{
    event Action<Game>? GameChosen;
    event Action<Game>? HideRequested;
    event Action<Game>? MarkRequested;
    event Action<Game>? EditRequested;

    /// <summary>To mark it, or to take the mark off.</summary>
    event Action<Game>? FavoriteRequested;

    /// <summary>To list only the favorites, or every game again.</summary>
    event Action? FavoritesFilterRequested;
    event Action<GameOrder>? OrderRequested;
    event Action? RandomRequested;

    /// <summary>0 for the week of today; otherwise how many weeks to move from the one on the screen.</summary>
    event Action<int>? WeekRequested;

    /// <summary>To start the game that was offered.</summary>
    event Action<Game>? PickAccepted;

    /// <summary>After the text was cleared.</summary>
    event Action? FiltersCleared;

    /// <summary>To list every game that matches the text.</summary>
    event Action? AllRequested;

    /// <summary>To put the filter of a tag, or to take it off.</summary>
    event Action<long>? TagFilterRequested;

    /// <summary>The menu with the tags of a game opens.</summary>
    event Action<Game>? TagsRequested;

    /// <summary>To put a tag on a game or take it off, while the menu stays open.</summary>
    event Action<Game, long, bool>? TagDecided;
    event Action<Game, string>? TagCreated;

    /// <summary>The menu of a game. While it is open its game must stay on the screen, or it stops working.</summary>
    event Action? MenuOpened;
    event Action? MenuClosed;
    event Action? QueryChanged;
    event Action? NsfwRequested;
    event Action? NsfwDismissed;
    event Action<string>? PinEntered;

    /// <summary>However it was closed, and after the text was cleared.</summary>
    event Action? Dismissed;

    string Query { get; }
    bool IsOpen { get; }

    /// <summary>True when the click being handled is the one that already closed the drawer.</summary>
    bool JustLostFocus { get; }

    /// <param name="bar">In physical pixels; the drawer hangs from it.</param>
    /// <param name="total">Games without searching, which give the height.</param>
    void Open(PixelRect bar, int columns, int total);

    void Dismiss();
    void ShowGames(IReadOnlyList<DrawerItem> games, int total);
    /// <summary>Also before opening, because the row of filters counts for the height.</summary>
    void ShowTools(DrawerTools tools);

    /// <summary>Offers one game, without starting it.</summary>
    /// <param name="hasOthers">False when it is the only one that can be offered.</param>
    void ShowPick(DrawerItem item, IReadOnlyList<string> tags, bool hasOthers);
    void ClosePick();
    void ShowWeek(PlayWeek week, DateTime today, bool hasEarlier, bool hasLater);

    /// <summary>In the menu that is opening.</summary>
    void ShowTagsOf(Game game, IReadOnlyList<DrawerTag> tags);
    void ShowTagError(string message);
    void CloseTagName();
    void CloseMenus();
    void AskPin(PinPrompt prompt);
    void ShowPinError(string message);
    void ShowNsfwState(bool isOn);
    void ShowError(string message);

    /// <summary>Whether the games are being brought up to date, which never stops the drawer from being used.</summary>
    void ShowBusy(bool isBusy);
}

public interface IGameLauncher
{
    /// <returns>False when Windows could not open it.</returns>
    bool Launch(Game game);
}
