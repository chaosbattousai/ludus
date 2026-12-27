using System.Net;
using System.Net.Http;
using System.Text;
using Ludus.Data.Web;

namespace Ludus.Tests;

public class ImageLinkClientTests
{
    private const string Page = "https://site.test/games/one";

    private sealed class Site : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Files { get; } = [];
        public List<string> Asked { get; } = [];
        public Exception? Error { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (Error is not null) throw Error;
            var url = request.RequestUri!.AbsoluteUri;
            Asked.Add(url);
            return Task.FromResult(Files.TryGetValue(url, out var body)
                ? new HttpResponseMessage { Content = new ByteArrayContent(body), RequestMessage = request }
                : new HttpResponseMessage(HttpStatusCode.NotFound) { RequestMessage = request });
        }
    }

    private readonly Site _site = new();

    private ImageLinkClient Client => new(new HttpClient(_site), webP => [.. Images.Png(), webP[^1]]);

    private void HasPage(string html) => _site.Files[Page] = Encoding.UTF8.GetBytes(html);

    [Fact]
    public async Task An_image_is_taken_as_it_is_whatever_its_name()
    {
        _site.Files["https://site.test/a.png"] = Images.Jpeg(4);
        Assert.Equal(Images.Jpeg(4), await Client.Fetch("  https://site.test/a.png\r\n", default));

        _site.Files["https://site.test/b"] = Images.Png(4);
        Assert.Equal(Images.Png(4), await Client.Fetch("https://site.test/b", default));
    }

    [Fact]
    public async Task A_WebP_is_converted()
    {
        _site.Files["https://site.test/a.webp"] = Images.WebP(9);
        Assert.Equal([.. Images.Png(), 9], await Client.Fetch("https://site.test/a.webp", default));
    }

    [Theory]
    [InlineData("""<meta property="og:image" content="https://cdn.test/c.jpg?a=1&amp;b=2">""", "https://cdn.test/c.jpg?a=1&b=2")]
    [InlineData("""<META content='https://cdn.test/c.jpg' data-x="1" property='og:image' />""", "https://cdn.test/c.jpg")]
    [InlineData("<meta\n  property=\"og:image:secure_url\"\n  content=\"https://cdn.test/c.jpg\">", "https://cdn.test/c.jpg")]
    [InlineData("""<meta property=og:image content="https://cdn.test/c.jpg">""", "https://cdn.test/c.jpg")]
    [InlineData("""<meta property=og:image content=https://cdn.test/c.jpg?a=1>""", "https://cdn.test/c.jpg?a=1")]
    [InlineData("""<meta property="og:image" content="/img/c.jpg">""", "https://site.test/img/c.jpg")]
    [InlineData("""<meta property="og:image" content="//cdn.test/c.jpg">""", "https://cdn.test/c.jpg")]
    [InlineData("""<meta name="twitter:image" content="https://cdn.test/c.jpg">""", "https://cdn.test/c.jpg")]
    [InlineData("""<meta name="twitter:image" content="https://cdn.test/t.jpg"><meta property="og:image" content="https://cdn.test/c.jpg">""", "https://cdn.test/c.jpg")]
    [InlineData("""<meta property="og:image" content=""><meta property="og:image" content="https://cdn.test/c.jpg">""", "https://cdn.test/c.jpg")]
    public async Task Of_a_page_the_image_it_announces_is_taken(string html, string image)
    {
        HasPage($"<html><head><meta property=\"og:image:width\" content=\"600\">{html}</head></html>");
        _site.Files[image] = Images.Jpeg(8);

        Assert.Equal(Images.Jpeg(8), await Client.Fetch(Page, default));
    }

    [Theory]
    [InlineData("<html>nothing</html>")]
    [InlineData("""<meta property="og:image" content="https://cdn.test/gone.jpg">""")]
    [InlineData("""<meta property="og:image" content="file:///C:/Windows/win.ini">""")]
    [InlineData("""<meta property="og:image" content="http://">""")]
    public async Task A_page_without_a_usable_image_gives_nothing(string html)
    {
        HasPage(html);
        Assert.Null(await Client.Fetch(Page, default));
    }

    [Fact]
    public async Task What_a_page_announces_is_not_followed_as_another_page()
    {
        HasPage($"""<meta property="og:image" content="{Page}">""");
        Assert.Null(await Client.Fetch(Page, default));
        Assert.Equal(2, _site.Asked.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("most wanted")]
    [InlineData(@"C:\covers\a.jpg")]
    [InlineData("file:///C:/covers/a.jpg")]
    [InlineData("ftp://site.test/a.jpg")]
    [InlineData("https://site.test/missing.jpg")]
    public async Task Anything_else_gives_nothing(string link) => Assert.Null(await Client.Fetch(link, default));

    [Fact]
    public async Task Without_network_or_in_time_it_gives_nothing_but_a_cancel_is_a_cancel()
    {
        _site.Error = new HttpRequestException("offline");
        Assert.Null(await Client.Fetch(Page, default));
        _site.Error = new TaskCanceledException("time out");
        Assert.Null(await Client.Fetch(Page, default));

        _site.Error = null;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Client.Fetch(Page, new CancellationToken(true)));
    }

    [Fact]
    public async Task More_than_10_MB_is_refused()
    {
        _site.Files[Page] = [.. Images.Jpeg(), .. new byte[10 * 1024 * 1024]];
        Assert.Null(await Client.Fetch(Page, default));
    }
}
