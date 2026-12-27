using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Ludus.Domain;

namespace Ludus.Data.Web;

/// <summary>Downloads the image of a link, or the one that a page announces to be shared with.</summary>
public partial class ImageLinkClient : IImageLinks
{
    /// <summary>The best first.</summary>
    private static readonly string[] Announced = ["og:image", "og:image:secure_url", "og:image:url", "twitter:image", "twitter:image:src"];

    private readonly HttpClient _http;
    private readonly Func<byte[], byte[]?> _toPng;

    /// <param name="http">A client not used yet; it is configured here.</param>
    /// <param name="toPng">Null when it cannot read the image.</param>
    public ImageLinkClient(HttpClient http, Func<byte[], byte[]?> toPng)
    {
        (_http, _toPng) = (http, toPng);
        _http.Timeout = TimeSpan.FromSeconds(15);
        _http.MaxResponseContentBufferSize = CoverFiles.MaxBytes;
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Ludus");
    }

    public async Task<byte[]?> Fetch(string link, CancellationToken ct)
    {
        if (await Download(link.Trim(), null, ct).ConfigureAwait(false) is not var (body, address)) return null;
        if (ToImage(body) is { } image) return image;

        // Only once: what a page announces must be an image.
        return FindImage(Encoding.UTF8.GetString(body)) is { } found
            && await Download(found, address, ct).ConfigureAwait(false) is var (announced, _)
                ? ToImage(announced)
                : null;
    }

    /// <summary>Told by the content: the name and the type that a site gives are often wrong.</summary>
    private byte[]? ToImage(byte[] body) =>
        ImageFormat.ExtensionOf(body) is not null ? body : ImageFormat.IsWebP(body) ? _toPng(body) : null;

    private static string? FindImage(string page)
    {
        var tags = MetaTag().Matches(page)
            .Select(tag => Attribute().Matches(tag.Value)
                .DistinctBy(a => a.Groups["name"].Value.ToLowerInvariant())
                .ToDictionary(a => a.Groups["name"].Value.ToLowerInvariant(), a => WebUtility.HtmlDecode(a.Groups["value"].Value).Trim()))
            .Where(tag => tag.GetValueOrDefault("content") is { Length: > 0 })
            .ToList();
        return Announced
            .SelectMany(name => tags.Where(tag => Is(tag, "property", name) || Is(tag, "name", name)))
            .Select(tag => tag["content"])
            .FirstOrDefault();

        static bool Is(Dictionary<string, string> tag, string attribute, string name) =>
            string.Equals(tag.GetValueOrDefault(attribute), name, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<(byte[] Body, Uri Address)?> Download(string link, Uri? page, CancellationToken ct)
    {
        var isAddress = page is null ? Uri.TryCreate(link, UriKind.Absolute, out var address) : Uri.TryCreate(page, link, out address);
        if (!isAddress || (address!.Scheme != Uri.UriSchemeHttps && address.Scheme != Uri.UriSchemeHttp)) return null;

        try
        {
            using var response = await _http.GetAsync(address, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            var body = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            // Where it ended after the redirections.
            return (body, response.RequestMessage?.RequestUri ?? address);
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // The time ran out.
            return null;
        }
    }

    // A page is not trusted: this kind takes a time that only grows with its length.
    [GeneratedRegex("""<meta\s(?:[^>"']|"[^"]*"|'[^']*')*>""", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex MetaTag();

    [GeneratedRegex("""(?<name>[\w:-]+)\s*=\s*(?:"(?<value>[^"]*)"|'(?<value>[^']*)'|(?<value>[^\s"'>]+))""", RegexOptions.NonBacktracking)]
    private static partial Regex Attribute();
}
