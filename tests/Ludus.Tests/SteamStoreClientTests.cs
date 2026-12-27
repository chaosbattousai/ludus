using System.Net.Http;
using System.Net;
using Ludus.Data.Steam;
using Ludus.Domain;

namespace Ludus.Tests;

public class SteamStoreClientTests
{
    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(answer(request));
        }
    }

    private static (SteamStoreClient, FakeHandler) Client(string body, HttpStatusCode status = HttpStatusCode.OK)
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(status) { Content = new StringContent(body) });
        return (new SteamStoreClient(new HttpClient(handler)), handler);
    }

    private static SteamStoreClient Failing(Exception error) => new(new HttpClient(new FakeHandler(_ => throw error)));

    private static string Details(string data) => "{\"292030\":{\"success\":true,\"data\":" + data + "}}";

    [Fact]
    public async Task Waits_15_seconds_and_identifies_itself_as_the_app_only()
    {
        var (client, handler) = Client("x");
        var http = new HttpClient(handler);
        _ = new SteamStoreClient(http);

        await client.Download("https://example.test/a.jpg", default);

        Assert.Equal(TimeSpan.FromSeconds(15), http.Timeout);
        Assert.Equal("Ludus", handler.Requests[0].Headers.UserAgent.ToString());
    }

    [Fact]
    public async Task The_search_term_is_escaped_and_the_matching_game_is_chosen()
    {
        var (client, handler) = Client("""
            {"total":3,"items":[
              {"type":"sub","name":"Tom & Jerry","id":1},
              {"type":"app","name":"Other","id":2},
              {"type":"app","name":"Tom & Jerry Party","id":3}]}
            """);

        Assert.Equal("3", await client.FindAppId("Tom & Jerry", default));
        Assert.Equal(
            "https://store.steampowered.com/api/storesearch/?term=Tom%20%26%20Jerry&cc=us&l=en",
            handler.Requests[0].RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task The_signs_of_a_brand_are_not_searched()
    {
        var (client, handler) = Client("""{"items":[{"type":"app","name":"F1® 25","id":3059520}]}""");

        Assert.Equal("3059520", await client.FindAppId("F1® 25", default));
        Assert.Contains("term=F1%2025&", handler.Requests[0].RequestUri!.AbsoluteUri);
    }

    [Theory]
    [InlineData("""{"total":0,"items":[]}""")]
    [InlineData("""{"items":[{"type":"app","name":"Other","id":2}]}""")]
    [InlineData("""{"items":"none"}""")]
    [InlineData("""{"items":[{"type":"app","name":5,"id":2}]}""")]
    [InlineData("""{"items":[{"type":"app","name":"Game","id":"x"}]}""")]
    [InlineData("""[]""")]
    [InlineData("<html></html>")]
    public async Task A_search_without_a_usable_answer_gives_nothing(string body) =>
        Assert.Null(await Client(body).Item1.FindAppId("Game", default));

    [Theory]
    [InlineData("""{"header_image":"https://a.test/h.jpg","content_descriptors":{"ids":[1,3]}}""", true)]
    [InlineData("""{"header_image":"https://a.test/h.jpg","content_descriptors":{"ids":[1,2,5]}}""", false)]
    [InlineData("""{"header_image":"https://a.test/h.jpg","content_descriptors":{"ids":[]}}""", false)]
    [InlineData("""{"header_image":"https://a.test/h.jpg"}""", false)]
    public async Task Only_descriptor_3_means_adult(string data, bool adult)
    {
        var (client, handler) = Client(Details(data));

        Assert.Equal(new StoreDetails("https://a.test/h.jpg", adult), await client.GetDetails("292030", default));
        // The "basic" filter alone leaves the descriptors out.
        Assert.Equal(
            "https://store.steampowered.com/api/appdetails?appids=292030&filters=basic,content_descriptors",
            handler.Requests[0].RequestUri!.AbsoluteUri);
    }

    [Theory]
    [InlineData("""{"292030":{"success":false}}""")]
    [InlineData("""{"292030":{"success":true,"data":[]}}""")]
    [InlineData("""{"292030":{"success":true,"data":{"content_descriptors":{"ids":"3"}}}}""")]
    [InlineData("""{"1":{"success":true,"data":{}}}""")]
    [InlineData("null")]
    [InlineData("<html></html>")]
    public async Task Details_in_an_unexpected_shape_are_no_answer(string body) =>
        Assert.Null(await Client(body).Item1.GetDetails("292030", default));

    [Fact]
    public async Task A_download_gives_the_bytes()
    {
        var (client, _) = Client("abc");

        Assert.Equal("abc"u8.ToArray(), await client.Download(client.DirectCoverUrl("292030"), default));
    }

    [Fact]
    public void The_direct_cover_address_uses_the_app_id() =>
        Assert.Equal("https://cdn.akamai.steamstatic.com/steam/apps/292030/header.jpg",
            Client("").Item1.DirectCoverUrl("292030"));

    [Fact]
    public async Task An_error_status_or_a_wrong_address_gives_nothing()
    {
        Assert.Null(await Client("no", HttpStatusCode.NotFound).Item1.Download("https://a.test/h.jpg", default));
        Assert.Null(await Client("no").Item1.Download("not an address", default));
        Assert.Null(await Client("no").Item1.Download("file:///C:/a.jpg", default));
    }

    [Fact]
    public async Task More_than_10_MB_is_not_downloaded() =>
        Assert.Null(await Client(new string('a', 10 * 1024 * 1024 + 1)).Item1.Download("https://a.test/h.jpg", default));

    [Fact]
    public async Task Being_offline_or_too_slow_throws_nothing()
    {
        Assert.Null(await Failing(new HttpRequestException()).FindAppId("Game", default));
        Assert.Null(await Failing(new TaskCanceledException()).GetDetails("292030", default));
        Assert.Null(await Failing(new HttpRequestException()).Download("https://a.test/h.jpg", default));
    }

    [Fact]
    public async Task A_cancellation_by_the_caller_is_not_swallowed()
    {
        var (client, _) = Client("x");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.Download("https://a.test/h.jpg", new CancellationToken(true)));
    }
}
