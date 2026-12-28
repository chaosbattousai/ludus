using Ludus.Data.Web;
using Ludus.Domain;

namespace Ludus.Tests;

public class ReleaseTests
{
    [Theory]
    [InlineData("v0.1.0-alpha.4", "0.1.0-alpha.3", true)]
    [InlineData("v0.1.0-alpha.10", "0.1.0-alpha.9", true)]
    [InlineData("v0.1.0-beta.1", "0.1.0-alpha.9", true)]
    [InlineData("v0.1.0", "0.1.0-alpha.9", true)]
    [InlineData("0.2.0-alpha.1", "0.1.0", true)]
    [InlineData("v0.1.0-alpha.1.1", "0.1.0-alpha.1", true)]
    [InlineData("v0.1.0-alpha.3", "0.1.0-alpha.3", false)]
    [InlineData("v0.1.0-alpha.3", "0.1.0-alpha.4", false)]
    [InlineData("v0.1.0-alpha.9", "0.1.0", false)]
    [InlineData("nightly", "0.1.0", false)]
    [InlineData("v1.2", "0.1.0", false)]
    [InlineData("v99999999999.0.0", "0.1.0", false)]
    [InlineData("", "0.1.0", false)]
    public void Only_a_later_version_is_new(string candidate, string current, bool expected) =>
        Assert.Equal(expected, ReleaseVersion.IsNewer(candidate, current));

    private sealed class FakeWeb(string? answer) : IStoreClient
    {
        public string? Url { get; private set; }
        public Task<byte[]?> Download(string url, CancellationToken ct)
        {
            Url = url;
            return Task.FromResult(answer is null ? null : System.Text.Encoding.UTF8.GetBytes(answer));
        }

        public Task<string?> FindAppId(string name, CancellationToken ct) => throw new NotSupportedException();
        public Task<StoreDetails?> GetDetails(string appId, CancellationToken ct) => throw new NotSupportedException();
        public string DirectCoverUrl(string appId) => throw new NotSupportedException();
    }

    [Fact]
    public async Task The_latest_release_has_its_version_and_its_page()
    {
        var web = new FakeWeb("""{"tag_name":"v0.1.0-alpha.4","html_url":"https://github.com/chaosbattousai/ludus/releases/tag/v0.1.0-alpha.4"}""");
        var latest = await new GitHubReleases(web).GetLatest(default);
        Assert.Equal(new Release("0.1.0-alpha.4", new Uri("https://github.com/chaosbattousai/ludus/releases/tag/v0.1.0-alpha.4")), latest);
        Assert.Equal("https://api.github.com/repos/chaosbattousai/ludus/releases/latest", web.Url);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not json")]
    [InlineData("""{"message":"Not Found"}""")]
    [InlineData("""{"tag_name":"v9.0.0","html_url":"https://example.com/ludus"}""")]
    [InlineData("""{"tag_name":"v9.0.0","html_url":"file:///C:/Windows/notepad.exe"}""")]
    public async Task Anything_else_is_no_answer(string? answer) => Assert.Null(await new GitHubReleases(new FakeWeb(answer)).GetLatest(default));
}
