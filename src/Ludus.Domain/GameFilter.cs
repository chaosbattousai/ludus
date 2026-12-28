using System.Globalization;

namespace Ludus.Domain;

/// <summary>Decides which games each screen lists.</summary>
public static class GameFilter
{
    /// <summary>NSFW games and the rest are never listed together.</summary>
    public static IReadOnlyList<Game> ForDrawer(
        IEnumerable<Game> games,
        IReadOnlyList<Platform> platforms,
        IReadOnlyList<LibraryFolder> folders,
        string query,
        bool showNsfw,
        GameOrder order = GameOrder.LastPlayed,
        bool onlyFavorites = false,
        TagFilter? tags = null)
    {
        var text = query.Trim();
        var listed = ForWeek(games, platforms, folders, showNsfw)
            .Where(g => g.IsInstalled)
            .Where(g => g.IsFavorite || !onlyFavorites)
            .Where(g => tags is null || tags.Matches(g.Id))
            .Where(g => Matches(g.Name, text))
            .OrderByDescending(g => g.IsFavorite);
        return (order switch
            {
                GameOrder.Name => listed,
                GameOrder.PlayTime => listed.ThenByDescending(g => g.PlaySeconds),
                _ => listed.ThenByDescending(g => g.LastPlayed)
            })
            .ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Every game, by name. While locked, those that are NSFW, or may be, are left out so that no screen names them.</summary>
    public static IReadOnlyList<Game> ForSettings(IEnumerable<Game> games, bool isUnlocked) =>
        games.Where(g => isUnlocked || !MayBeNsfw(g)).OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>The ones whose time may be seen: as in the drawer, and also the ones that are not installed any more.</summary>
    public static IReadOnlyList<Game> ForWeek(
        IEnumerable<Game> games, IReadOnlyList<Platform> platforms, IReadOnlyList<LibraryFolder> folders, bool showNsfw)
    {
        var enabledPlatforms = platforms.Where(p => p.IsEnabled).Select(p => p.Id).ToHashSet();
        var disabledFolders = folders.Where(f => !f.IsEnabled).Select(f => f.Id).ToHashSet();
        return games
            .Where(g => !g.IsHidden && g.IsNsfw == showNsfw && !IsMarkPending(g))
            .Where(g => enabledPlatforms.Contains(g.PlatformId))
            .Where(g => g.LibraryFolderId is not { } folder || !disabledFolders.Contains(folder))
            .ToList();
    }

    internal static bool MayBeNsfw(Game game) => game.IsNsfw || IsMarkPending(game);

    /// <summary>A new game of a store waits for the answer, or it could show an adult title for a moment.</summary>
    private static bool IsMarkPending(Game game) => game is { IsDetected: true, IsNsfwDecided: false, StoreAttemptedAt: null };

    private static bool Matches(string name, string text) =>
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(name, text, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}
