using Ludus.Data.Steam;
using Ludus.Domain;

namespace Ludus.Tests;

public class SteamTagClientTests
{
    private sealed class FakeStore(Func<string, string?> answer) : IStoreClient
    {
        public List<string> Urls { get; } = [];

        public Task<byte[]?> Download(string url, CancellationToken ct)
        {
            Urls.Add(url);
            var body = answer(url);
            return Task.FromResult(body is null ? null : System.Text.Encoding.UTF8.GetBytes(body));
        }

        public Task<string?> FindAppId(string name, CancellationToken ct) => throw new NotSupportedException();
        public Task<StoreDetails?> GetDetails(string appId, CancellationToken ct) => throw new NotSupportedException();
        public string DirectCoverUrl(string appId) => throw new NotSupportedException();
    }

    private const string Items = "https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=";

    private static (SteamTagClient, FakeStore) Client(Func<string, string?> answer)
    {
        var store = new FakeStore(answer);
        return (new SteamTagClient(store), store);
    }

    private static (SteamTagClient, FakeStore) Client(string? body) => Client(_ => body);

    private static string Answer(params string[] items) => "{\"response\":{\"store_items\":[" + string.Join(',', items) + "]}}";

    private static string Game(string appId) => "{\"appid\":" + appId + ",\"success\":1,\"tags\":[{\"tagid\":19,\"weight\":1}]}";

    private static string Request(string url) => Uri.UnescapeDataString(url[Items.Length..]);

    [Fact]
    public async Task Tags_come_by_votes_whatever_the_order_of_the_answer()
    {
        var (client, _) = Client(Answer(
            """{"appid":10,"success":1,"tags":[{"tagid":1,"weight":5},{"tagid":19,"weight":632},{"tagid":3,"weight":40}]}"""));

        var tags = await client.GetTags(["10"], default);

        Assert.Equal([19L, 3, 1], tags!["10"]);
    }

    [Fact]
    public async Task Several_games_go_in_one_request()
    {
        var (client, store) = Client(Answer(Game("10"), Game("20")));

        var tags = await client.GetTags(["10", "20"], default);

        var url = Assert.Single(store.Urls);
        Assert.StartsWith(Items, url);
        Assert.DoesNotContain('{', url);
        Assert.Equal(
            """{"ids":[{"appid":10},{"appid":20}],"context":{"language":"english","country_code":"US"},"data_request":{"include_tag_count":20}}""",
            Request(url));
        Assert.Equal(["10", "20"], tags!.Keys.Order());
    }

    [Fact]
    public async Task More_than_50_games_go_in_several_requests()
    {
        var ids = Enumerable.Range(1, 51).Select(i => i.ToString()).ToList();
        var (client, store) = Client(url => Answer(ids
            .Where(id => Request(url).Contains($"{{\"appid\":{id}}}"))
            .Select(Game).ToArray()));

        var tags = await client.GetTags(ids, default);

        Assert.Equal(2, store.Urls.Count);
        Assert.Equal(51, tags!.Count);
    }

    [Fact]
    public async Task A_game_without_tags_has_an_empty_list()
    {
        var (client, _) = Client(Answer("""{"appid":10,"success":1}"""));

        var tags = await client.GetTags(["10"], default);

        Assert.Empty(tags!["10"]);
    }

    [Fact]
    public async Task A_game_that_Steam_does_not_know_is_absent()
    {
        var (client, _) = Client(Answer("""{"appid":10,"success":8}""", Game("20")));

        var tags = await client.GetTags(["10", "20"], default);

        Assert.Equal(["20"], tags!.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("<html></html>")]
    public async Task Without_answer_or_with_another_body_there_is_nothing(string? body)
    {
        var (client, _) = Client(body);

        Assert.Null(await client.GetTags(["10"], default));
        Assert.Null(await client.GetNames("english", default));
    }

    [Fact]
    public async Task If_one_of_the_requests_fails_there_is_nothing()
    {
        var ids = Enumerable.Range(1, 51).Select(i => i.ToString()).ToList();
        var (client, _) = Client(url => Request(url).Contains("{\"appid\":51}") ? null : Answer(Game("1")));

        Assert.Null(await client.GetTags(ids, default));
    }

    [Fact]
    public async Task An_id_that_is_not_a_number_is_not_sent()
    {
        var (client, store) = Client(Answer(Game("10")));

        await client.GetTags(["abc", "10", "", "-3", "0"], default);

        Assert.Contains("\"ids\":[{\"appid\":10}]", Request(Assert.Single(store.Urls)));
    }

    [Fact]
    public async Task Without_games_nothing_is_asked()
    {
        var (client, store) = Client(Answer());

        Assert.Empty((await client.GetTags([], default))!);
        Assert.Empty((await client.GetTags(["abc"], default))!);
        Assert.Empty(store.Urls);
    }

    [Fact]
    public async Task The_names_come_in_the_language_asked_for()
    {
        var (client, store) = Client(
            """{"response":{"tags":[{"tagid":19,"name":" Acción "},{"tagid":2,"name":"  "},{"tagid":3}]}}""");

        var names = await client.GetNames("spanish", default);

        Assert.Equal([new SteamTag(19, "Acción")], names);
        Assert.Equal("https://api.steampowered.com/IStoreService/GetTagList/v1/?language=spanish", Assert.Single(store.Urls));
    }
}
