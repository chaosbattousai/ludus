namespace Ludus.Domain;

/// <summary>What a store says about one of its games.</summary>
public record StoreDetails(string? HeaderUrl, bool IsAdult);

/// <summary>The online side of a store. A null answer means "no answer": offline, unknown or unreadable, never an error.</summary>
public interface IStoreClient
{
    Task<string?> FindAppId(string name, CancellationToken ct);
    Task<StoreDetails?> GetDetails(string appId, CancellationToken ct);
    Task<byte[]?> Download(string url, CancellationToken ct);

    /// <summary>Where the cover usually is, without asking the store first.</summary>
    string DirectCoverUrl(string appId);
}

public static class StoreLookup
{
    /// <summary>By the name of the game and then by the one of its folder.</summary>
    public static async Task<string?> FindAppId(this IStoreClient store, Game game, CancellationToken ct)
    {
        if (await store.FindAppId(game.Name, ct) is { } appId) return appId;
        return game.FolderName is { } folder && folder != game.Name ? await store.FindAppId(folder, ct) : null;
    }
}

/// <summary>Images that the user gives as a link.</summary>
public interface IImageLinks
{
    /// <param name="link">An image, or a page that announces one.</param>
    /// <returns>A JPG or PNG, or null when there is none.</returns>
    Task<byte[]?> Fetch(string link, CancellationToken ct);
}

/// <summary>
/// The app's own copies of the covers, named after the game so a new one replaces the old one.
/// Those that keep a file return its name, or null when there is nothing valid to keep.
/// </summary>
public interface ICoverFiles
{
    string? CopyFromSteam(long gameId, string appId);
    string? Save(long gameId, byte[] image);
    string? Import(long gameId, string path);
    string PathOf(string file);
    void Delete(string file);
}

/// <summary>The tags of the games in Steam.</summary>
public interface IStoreTags
{
    /// <summary>The tags of each game that Steam knows, most voted first. Null: no answer.</summary>
    Task<IReadOnlyDictionary<string, IReadOnlyList<long>>?> GetTags(IReadOnlyList<string> appIds, CancellationToken ct);

    /// <summary>Every tag there is. Null: no answer.</summary>
    Task<IReadOnlyList<SteamTag>?> GetNames(string language, CancellationToken ct);
}
