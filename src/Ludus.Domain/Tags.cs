namespace Ludus.Domain;

/// <summary>What a game is about: one of the program or of the user.</summary>
/// <param name="Code">Null for one of the user.</param>
/// <param name="Name">Empty while the program names it, in the language in use.</param>
/// <param name="SteamTagIds">The tags of Steam that put this one on a game.</param>
public record Tag(long Id, string? Code, string Name, IReadOnlyList<long> SteamTagIds)
{
    /// <summary>The name to show.</summary>
    public string Title => Name.Length > 0 ? Name : NameOf(Code);

    private static string NameOf(string? code) => code switch
    {
        "action" => Texts.Get("tags.action"),
        "adventure" => Texts.Get("tags.adventure"),
        "coop" => Texts.Get("tags.coop"),
        "fighting" => Texts.Get("tags.fighting"),
        "horror" => Texts.Get("tags.horror"),
        "multiplayer" => Texts.Get("tags.multiplayer"),
        "open_world" => Texts.Get("tags.open_world"),
        "platformer" => Texts.Get("tags.platformer"),
        "puzzle" => Texts.Get("tags.puzzle"),
        "racing" => Texts.Get("tags.racing"),
        "rhythm" => Texts.Get("tags.rhythm"),
        "roguelike" => Texts.Get("tags.roguelike"),
        "rpg" => Texts.Get("tags.rpg"),
        "rts" => Texts.Get("tags.rts"),
        "shooter" => Texts.Get("tags.shooter"),
        "simulation" => Texts.Get("tags.simulation"),
        "sports" => Texts.Get("tags.sports"),
        "stealth" => Texts.Get("tags.stealth"),
        "strategy" => Texts.Get("tags.strategy"),
        "survival" => Texts.Get("tags.survival"),
        // One of a later version.
        _ => code ?? ""
    };
}

/// <summary>One of the tags that the players put to the games in Steam.</summary>
public record SteamTag(long Id, string Name);

/// <summary>That the user put a tag on a game, or took it off.</summary>
public record TagDecision(long GameId, long TagId, bool IsOn);

/// <param name="AskedAt">Local time of the last answer.</param>
/// <param name="SteamTagIds">The most voted first.</param>
public record GameSteamTags(long GameId, DateTime AskedAt, IReadOnlyList<long> SteamTagIds);
