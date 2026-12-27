using Ludus.App.Interop;
using Ludus.Domain;

namespace Ludus.App.Controllers;

public enum PinPrompt { Current, New, Repeat }

public record DrawerItem(Game Game, string PlatformCode, string? CoverPath);

/// <summary>What the drawer offers to find a game, apart from the search.</summary>
public record DrawerTools(bool HasFavorites, bool OnlyFavorites, GameOrder Order);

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

    /// <summary>To start the game that was offered.</summary>
    event Action<Game>? PickAccepted;

    /// <summary>After the text was cleared.</summary>
    event Action? FiltersCleared;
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
    void ShowPick(DrawerItem item, bool hasOthers);
    void ClosePick();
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
