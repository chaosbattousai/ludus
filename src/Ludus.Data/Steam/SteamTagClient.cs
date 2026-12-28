using System.Globalization;
using System.Text.Json;
using Ludus.Data.Web;
using Ludus.Domain;

namespace Ludus.Data.Steam;

/// <summary>The tags that the players put to the games in Steam, without account or key.</summary>
public class SteamTagClient(IStoreClient store) : IStoreTags
{
    private const int GamesPerRequest = 50;
    private const int TagsPerGame = 20;
    private const string Api = "https://api.steampowered.com";

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<long>>?> GetTags(IReadOnlyList<string> appIds, CancellationToken ct)
    {
        var ids = appIds
            .Select(id => long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0)
            .Where(number => number > 0)
            .Distinct();

        var tags = new Dictionary<string, IReadOnlyList<long>>();
        foreach (var batch in ids.Chunk(GamesPerRequest))
        {
            var games = StoreJson.Read(await store.Download(TagsUrl(batch), ct), ReadGames);
            if (games is null) return null;

            foreach (var (appId, gameTags) in games) tags[appId] = gameTags;
        }

        return tags;
    }

    public async Task<IReadOnlyList<SteamTag>?> GetNames(string language, CancellationToken ct)
    {
        var url = $"{Api}/IStoreService/GetTagList/v1/?language={Uri.EscapeDataString(language)}";
        return StoreJson.Read(await store.Download(url, ct), root => root
            .GetProperty("response").GetProperty("tags").EnumerateArray()
            .Select(tag => new SteamTag(
                tag.GetProperty("tagid").GetInt64(),
                tag.TryGetProperty("name", out var name) ? name.GetString()?.Trim() ?? "" : ""))
            .Where(tag => tag.Name.Length > 0)
            .ToList());
    }

    private static string TagsUrl(IEnumerable<long> appIds)
    {
        var request = JsonSerializer.Serialize(new
        {
            ids = appIds.Select(id => new { appid = id }),
            context = new { language = "english", country_code = "US" },
            data_request = new { include_tag_count = TagsPerGame }
        });
        return $"{Api}/IStoreBrowseService/GetItems/v1/?input_json={Uri.EscapeDataString(request)}";
    }

    private static List<(string AppId, IReadOnlyList<long> Tags)> ReadGames(JsonElement root) => root
        .GetProperty("response").GetProperty("store_items").EnumerateArray()
        .Where(game => game.GetProperty("success").GetInt32() == 1)
        .Select(game => (game.GetProperty("appid").GetInt64().ToString(CultureInfo.InvariantCulture), ReadTags(game)))
        .ToList();

    private static IReadOnlyList<long> ReadTags(JsonElement game) =>
        game.TryGetProperty("tags", out var tags)
            ? tags.EnumerateArray()
                .OrderByDescending(tag => tag.GetProperty("weight").GetInt64())
                .Select(tag => tag.GetProperty("tagid").GetInt64())
                .ToList()
            : [];
}
