namespace Ludus.Domain;

/// <summary>What cannot be deleted because code depends on it or because the next scan would bring it back.</summary>
public static class DeletionRules
{
    public static bool CanDelete(Platform platform, bool hasGames) => !platform.IsBuiltIn && !hasGames;

    public static bool CanDelete(LibraryFolder folder) => !folder.IsDetected;

    public static bool CanDelete(Game game) => !(game.IsDetected && game.IsInstalled);
}
