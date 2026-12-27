using Ludus.App.Interop;
using Ludus.Domain;

namespace Ludus.App.Controllers;

public enum PinPrompt { Current, New, Repeat }

public record DrawerItem(Game Game, string PlatformCode, string? CoverPath);

public interface IDrawerView
{
    event Action<Game>? GameChosen;
    event Action<Game>? HideRequested;
    event Action<Game>? MarkRequested;
    event Action<Game>? EditRequested;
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
