using Ludus.Domain;

namespace Ludus.Data.Web;

/// <summary>The published versions of the program, without account or key.</summary>
public class GitHubReleases(IStoreClient web) : IReleases
{
    private static readonly string Latest = $"https://api.github.com/repos{AboutInfo.Site.AbsolutePath}/releases/latest";

    public async Task<Release?> GetLatest(CancellationToken ct) => StoreJson.Read(await web.Download(Latest, ct), root =>
    {
        var version = root.GetProperty("tag_name").GetString()?.TrimStart('v') ?? "";
        // The page is opened with a click, so it must be one of the project.
        return Uri.TryCreate(root.GetProperty("html_url").GetString(), UriKind.Absolute, out var page) &&
            page.AbsoluteUri.StartsWith($"{AboutInfo.Site}/releases/", StringComparison.OrdinalIgnoreCase)
                ? new Release(version, page)
                : null;
    });
}
