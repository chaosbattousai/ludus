using Ludus.Domain;

namespace Ludus.App.Controllers;

public class PlatformsController(IPlatformRepository platforms, IGameRepository games, ILibrarySync sync, Action<Exception> logError)
    : LibraryEditor(sync, logError)
{
    public IReadOnlyList<Platform> List() => platforms.List();

    /// <param name="id">Null for a new one.</param>
    /// <returns>The message to show, or null when it went well.</returns>
    public string? Save(long? id, string name)
    {
        var clean = name.Trim();
        if (EditRules.CheckPlatformName(clean, id, platforms.List()) is { } wrong) return wrong;

        if (id is { } known && platforms.Get(known) is { } platform)
        {
            // The name that the program gives stays its own, or it would no longer change with the language.
            if (clean != platform.Title) platforms.Update(platform with { Name = clean });
        }
        else platforms.Add(new Platform(0, $"user-{Guid.NewGuid():N}", clean, true, false));
        Announce();
        return null;
    }

    public void SetEnabled(long id, bool isEnabled)
    {
        if (platforms.Get(id) is not { } platform) return;
        platforms.Update(platform with { IsEnabled = isEnabled });
        AnnounceAndSync();
    }

    public string? Delete(long id)
    {
        if (platforms.Get(id) is not { } platform) return null;
        if (!DeletionRules.CanDelete(platform, games.List().Any(g => g.PlatformId == id)))
        {
            return platform.IsBuiltIn ? Texts.Format("platforms.built_in", platform.Title) : Texts.Get("platforms.has_games");
        }

        platforms.Delete(id);
        Announce();
        return null;
    }
}
