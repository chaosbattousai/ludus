using System.Text.Json;
using Ludus.Domain;

namespace Ludus.Data.Steam;

/// <summary>The public store of Steam, without account or key.</summary>
public class SteamStoreClient : IStoreClient
{
    private const int AdultSexualContent = 3;
    private const string Store = "https://store.steampowered.com/api";

    private readonly HttpClient _http;

    /// <param name="http">A client not used yet; it is configured here.</param>
    public SteamStoreClient(HttpClient http)
    {
        _http = http;
        _http.Timeout = TimeSpan.FromSeconds(15);
        _http.MaxResponseContentBufferSize = CoverFiles.MaxBytes;
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Ludus");
    }

    public string DirectCoverUrl(string appId) => $"https://cdn.akamai.steamstatic.com/steam/apps/{appId}/header.jpg";

    public async Task<string?> FindAppId(string name, CancellationToken ct)
    {
        var url = $"{Store}/storesearch/?term={Uri.EscapeDataString(NameMatcher.WithoutMarks(name))}&cc=us&l=en";
        return Read(await Download(url, ct), root =>
        {
            var apps = root.GetProperty("items").EnumerateArray()
                .Where(i => !i.TryGetProperty("type", out var type) || type.GetString() == "app")
                .Select(i => (Id: i.GetProperty("id").GetInt64(), Name: i.GetProperty("name").GetString() ?? ""))
                .ToList();
            return NameMatcher.BestIndex(name, apps.Select(a => a.Name).ToList()) is { } index
                ? apps[index].Id.ToString()
                : null;
        });
    }

    public async Task<StoreDetails?> GetDetails(string appId, CancellationToken ct)
    {
        // "basic" alone leaves the content descriptors out.
        var url = $"{Store}/appdetails?appids={Uri.EscapeDataString(appId)}&filters=basic,content_descriptors";
        return Read(await Download(url, ct), root =>
        {
            var app = root.GetProperty(appId);
            if (!app.GetProperty("success").GetBoolean()) return null;

            var data = app.GetProperty("data");
            var header = data.TryGetProperty("header_image", out var image) ? image.GetString() : null;
            var isAdult = data.TryGetProperty("content_descriptors", out var descriptors) &&
                descriptors.GetProperty("ids").EnumerateArray().Select(id => id.GetInt32()).ToList().Contains(AdultSexualContent);
            return new StoreDetails(header, isAdult);
        });
    }

    public async Task<byte[]?> Download(string url, CancellationToken ct)
    {
        // The address may come from a store answer.
        if (!Uri.TryCreate(url, UriKind.Absolute, out var address) ||
            (address.Scheme != Uri.UriSchemeHttps && address.Scheme != Uri.UriSchemeHttp))
        {
            return null;
        }

        try
        {
            using var response = await _http.GetAsync(address, ct);
            return response.IsSuccessStatusCode ? await response.Content.ReadAsByteArrayAsync(ct) : null;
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

    /// <summary>A body that is not the expected JSON counts as no answer.</summary>
    private static T? Read<T>(byte[]? body, Func<JsonElement, T?> read) where T : class
    {
        if (body is null) return null;

        try
        {
            using var json = JsonDocument.Parse(body);
            return read(json.RootElement);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return null;
        }
    }
}
