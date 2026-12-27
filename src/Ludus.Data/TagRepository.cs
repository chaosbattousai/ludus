using System.Text.Json;
using Ludus.Domain;

namespace Ludus.Data;

public class TagRepository(Database database) : ITagRepository
{
    public IReadOnlyList<Tag> List() => Read("");

    public Tag? Get(long id) => Read("WHERE t.id = $id", ("$id", id)).SingleOrDefault();

    public long Add(Tag tag) =>
        database.InTransaction(run =>
        {
            var id = run("INSERT INTO tags (code, name) VALUES ($code, $name) RETURNING id", [("$code", tag.Code), ("$name", tag.Name)])!.Value;
            Feed(run, id, tag.SteamTagIds);
            return id;
        });

    /// <summary>The code of a tag never changes.</summary>
    public void Update(Tag tag) =>
        database.InTransaction(run =>
        {
            run("UPDATE tags SET name = $name WHERE id = $id", [("$id", tag.Id), ("$name", tag.Name)]);
            run("DELETE FROM tag_steam_tags WHERE tag_id = $id", [("$id", tag.Id)]);
            Feed(run, tag.Id, tag.SteamTagIds);
            return tag.Id;
        });

    public void Delete(long id) => database.Execute("DELETE FROM tags WHERE id = $id", ("$id", id));

    public IReadOnlyList<TagDecision> Decisions() =>
        database.Query("SELECT game_id, tag_id, is_on FROM game_tag_decisions", r => new TagDecision(r.GetInt64(0), r.GetInt64(1), r.GetBoolean(2)));

    public void Decide(TagDecision decision) =>
        database.Execute(
            """
            INSERT INTO game_tag_decisions (game_id, tag_id, is_on)
            SELECT g.id, t.id, $isOn FROM games g, tags t WHERE g.id = $gameId AND t.id = $tagId
            ON CONFLICT (game_id, tag_id) DO UPDATE SET is_on = excluded.is_on
            """,
            ("$gameId", decision.GameId), ("$tagId", decision.TagId), ("$isOn", decision.IsOn));

    public IReadOnlyList<GameSteamTags> SteamTagsOfGames() =>
        database.Query(
                """
                SELECT r.game_id, r.asked_at, t.steam_tag_id
                FROM game_steam_requests r LEFT JOIN game_steam_tags t ON t.game_id = r.game_id
                ORDER BY r.game_id, t.position
                """,
                r => (GameId: r.GetInt64(0), AskedAt: Database.ToDateTime(r.GetString(1)), SteamTagId: r.IsDBNull(2) ? (long?)null : r.GetInt64(2)))
            .GroupBy(r => (r.GameId, r.AskedAt))
            .Select(g => new GameSteamTags(g.Key.GameId, g.Key.AskedAt, [.. g.Select(r => r.SteamTagId).OfType<long>()]))
            .ToList();

    public void SaveSteamTags(GameSteamTags tags) =>
        database.InTransaction(run =>
        {
            // The game may have been deleted while Steam answered.
            run(
                """
                INSERT INTO game_steam_requests (game_id, asked_at) SELECT id, $askedAt FROM games WHERE id = $id
                ON CONFLICT (game_id) DO UPDATE SET asked_at = excluded.asked_at
                """,
                [("$id", tags.GameId), ("$askedAt", Database.ToText(tags.AskedAt))]);
            run("DELETE FROM game_steam_tags WHERE game_id = $id", [("$id", tags.GameId)]);
            return run(
                """
                INSERT INTO game_steam_tags (game_id, steam_tag_id, position)
                SELECT g.id, j.value, j.key FROM games g, json_each($tags) j WHERE g.id = $id
                """,
                [("$id", tags.GameId), ("$tags", JsonSerializer.Serialize(tags.SteamTagIds.Distinct()))]);
        });

    public IReadOnlyList<SteamTag> SteamTags(string language) =>
        database.Query("SELECT id, name FROM steam_tags WHERE language = $language", r => new SteamTag(r.GetInt64(0), r.GetString(1)), ("$language", language));

    public void SaveSteamTags(string language, IReadOnlyList<SteamTag> tags) =>
        database.InTransaction(run =>
        {
            run("DELETE FROM steam_tags WHERE language = $language", [("$language", language)]);
            return run(
                """
                INSERT INTO steam_tags (id, language, name)
                SELECT json_extract(value, '$.Id'), $language, json_extract(value, '$.Name') FROM json_each($tags)
                """,
                [("$language", language), ("$tags", JsonSerializer.Serialize(tags.DistinctBy(t => t.Id)))]);
        });

    private List<Tag> Read(string where, params (string, object?)[] parameters) =>
        database.Query(
                $"SELECT t.id, t.code, t.name, s.steam_tag_id FROM tags t LEFT JOIN tag_steam_tags s ON s.tag_id = t.id {where} ORDER BY t.id, s.steam_tag_id",
                r => (Id: r.GetInt64(0), Code: Database.ToNullableText(r, 1), Name: r.GetString(2), SteamTagId: r.IsDBNull(3) ? (long?)null : r.GetInt64(3)),
                parameters)
            .GroupBy(r => (r.Id, r.Code, r.Name))
            .Select(g => new Tag(g.Key.Id, g.Key.Code, g.Key.Name, [.. g.Select(r => r.SteamTagId).OfType<long>()]))
            .ToList();

    private static void Feed(Database.Run run, long id, IReadOnlyList<long> steamTagIds) =>
        run(
            "INSERT INTO tag_steam_tags (tag_id, steam_tag_id) SELECT $id, value FROM json_each($tags)",
            [("$id", id), ("$tags", JsonSerializer.Serialize(steamTagIds.Distinct()))]);
}
