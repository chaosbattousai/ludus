using Ludus.Domain;

namespace Ludus.App.Controllers;

/// <summary>The tags and what of Steam puts each one. A change needs no scan of the stores.</summary>
public class TagsController(ITagRepository tags, IGameRepository games, ISettingsRepository settings, Func<bool> isUnlocked)
{
    public event Action? Changed;

    public IReadOnlyList<Tag> List()
    {
        var all = tags.List();
        var ofGames = TagRules.OfGames(all, tags.SteamTagsOfGames(), tags.Decisions(), settings.Get().SteamTagLimit);
        return TagRules.Visible(all, ofGames, games.List(), isUnlocked());
    }

    /// <summary>By name. Empty until Steam answers with them.</summary>
    public IReadOnlyList<SteamTag> SteamTags() =>
        [.. tags.SteamTags(Texts.Get("language.steam")).OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)];

    /// <param name="id">Null for a new one.</param>
    /// <returns>The message to show, or null when it went well.</returns>
    public string? Save(long? id, string name, IReadOnlyList<long> steamTagIds)
    {
        var clean = name.Trim();
        // The hidden ones too: two tags cannot have the same name.
        var all = tags.List();
        if (EditRules.CheckTagName(clean, id, all) is { } wrong) return wrong;

        if (all.FirstOrDefault(t => t.Id == id) is { } known)
        {
            // With the name that the program gives it, a tag follows the language.
            var followsLanguage = known.Code is not null && clean == (known with { Name = "" }).Title;
            tags.Update(known with { Name = followsLanguage ? "" : clean, SteamTagIds = steamTagIds });
        }
        else tags.Add(new Tag(0, null, clean, steamTagIds));

        Changed?.Invoke();
        return null;
    }

    public void Delete(long id)
    {
        tags.Delete(id);
        Changed?.Invoke();
    }
}
