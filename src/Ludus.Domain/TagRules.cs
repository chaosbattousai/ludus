namespace Ludus.Domain;

/// <summary>The games that have every one of some tags.</summary>
public record TagFilter(IReadOnlyDictionary<long, IReadOnlySet<long>> OfGames, IReadOnlySet<long> Wanted)
{
    public bool Matches(long gameId) => Wanted.Count == 0 || (OfGames.TryGetValue(gameId, out var own) && Wanted.IsSubsetOf(own));
}

/// <summary>Decides which tags each game has, and which ones can be seen.</summary>
public static class TagRules
{
    /// <summary>Always calculated, so a change of what feeds a tag or of the limit counts at once.</summary>
    /// <param name="limit">How many of the tags of Steam count for each game: the last ones say little of it.</param>
    /// <returns>The ids of the tags of each game. A game without tags is absent.</returns>
    public static IReadOnlyDictionary<long, IReadOnlySet<long>> OfGames(
        IReadOnlyList<Tag> tags, IReadOnlyList<GameSteamTags> steam, IReadOnlyList<TagDecision> decisions, int limit)
    {
        var fedBy = tags.SelectMany(t => t.SteamTagIds.Select(id => (SteamTag: id, Tag: t.Id))).ToLookup(f => f.SteamTag, f => f.Tag);
        var found = steam.ToDictionary(g => g.GameId, g => g.SteamTagIds.Take(limit).SelectMany(id => fedBy[id]).ToHashSet());
        foreach (var (gameId, tagId, isOn) in decisions)
        {
            if (!found.TryGetValue(gameId, out var own)) found[gameId] = own = [];
            if (isOn) own.Add(tagId);
            else own.Remove(tagId);
        }

        return found.Where(g => g.Value.Count > 0).ToDictionary(g => g.Key, g => (IReadOnlySet<long>)g.Value);
    }

    /// <summary>
    /// By title. While locked, without the ones named by the user that only NSFW games have, or games that may be: the name could tell
    /// what they are.
    /// </summary>
    public static IReadOnlyList<Tag> Visible(
        IReadOnlyList<Tag> tags, IReadOnlyDictionary<long, IReadOnlySet<long>> ofGames, IReadOnlyList<Game> games, bool isUnlocked)
    {
        var plain = TagsOf(games.Where(g => !GameFilter.MayBeNsfw(g)));
        var secret = TagsOf(games.Where(GameFilter.MayBeNsfw)).Except(plain).ToHashSet();
        return tags
            .Where(t => isUnlocked || t is { Code: not null, Name: "" } || !secret.Contains(t.Id))
            .OrderBy(t => t.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        HashSet<long> TagsOf(IEnumerable<Game> some) => some.SelectMany(g => ofGames.GetValueOrDefault(g.Id) ?? new HashSet<long>()).ToHashSet();
    }
}
