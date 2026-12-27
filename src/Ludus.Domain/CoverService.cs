namespace Ludus.Domain;

/// <summary>Gives installed games the cover they lack and, to the detected ones, the adult mark of the store.</summary>
public class CoverService(
    IGameRepository games, IPlatformRepository platforms, IStoreClient store, ICoverFiles files,
    ISettingsRepository settings, TimeProvider clock)
{
    private const string SteamCode = "steam";
    private static readonly TimeSpan RetryAfter = TimeSpan.FromHours(24);

    // One request at a time, and no game asked twice by overlapping calls.
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <param name="onChange">Called after each game that changed, from the thread of this work.</param>
    /// <returns>True when a cover or a mark changed.</returns>
    public async Task<bool> FillMissing(CancellationToken ct, Action? onChange = null)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var steamId = platforms.List().FirstOrDefault(p => p.Code == SteamCode)?.Id;
            var changed = false;
            foreach (var id in games.List().Where(g => g.IsInstalled).Select(g => g.Id).ToList())
            {
                ct.ThrowIfCancellationRequested();
                // Read at its turn: the ones before it may have taken long.
                if (games.Get(id) is { IsInstalled: true } game)
                {
                    changed |= await Fill(game, game.IsDetected && game.PlatformId == steamId ? game.ExternalId : null, onChange, ct);
                    if (games.Get(id) != game) onChange?.Invoke();
                }
            }

            return changed;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <param name="steamAppId">Null for a game that Steam did not report.</param>
    private async Task<bool> Fill(Game game, string? steamAppId, Action? onChange, CancellationToken ct)
    {
        var changed = false;
        if (steamAppId is not null && NeedsCover(game))
        {
            changed = SaveCover(game.Id, () => files.CopyFromSteam(game.Id, steamAppId));
            if (games.Get(game.Id) is not { } copied) return changed;
            game = copied;
        }

        var needsMark = game is { IsDetected: true, IsNsfwDecided: false } && settings.Get().MarkAdult;
        if (!NeedsCover(game) && !needsMark) return changed;
        if (game.StoreAttemptedAt is { } last && Now - last < RetryAfter) return changed;

        StoreDetails? details = null;
        var asked = false;
        // What Steam did not report is looked up by name.
        var appId = steamAppId ?? await FindByName(game, ct);
        if (needsMark && appId is not null)
        {
            details = await store.GetDetails(appId, ct);
            asked = true;
            if (details is not null && SaveMark(game.Id, details.IsAdult))
            {
                changed = true;
                // The cover may take long, and an adult game must leave the screen now.
                if (details.IsAdult && NeedsCover(game)) onChange?.Invoke();
            }
        }

        if (appId is not null && NeedsCover(game))
        {
            var saved = steamAppId is null && SaveCover(game.Id, () => files.CopyFromSteam(game.Id, appId));
            saved = saved || await Download(game.Id, store.DirectCoverUrl(appId), ct);
            if (!saved)
            {
                if (!asked) details = await store.GetDetails(appId, ct);
                if (details?.HeaderUrl is { } header) saved = await Download(game.Id, header, ct);
            }

            changed |= saved;
        }

        // What is still missing waits for tomorrow.
        games.Modify(game.Id, after =>
            NeedsCover(after) || (needsMark && !after.IsNsfwDecided) ? after with { StoreAttemptedAt = Now } : after);

        return changed;
    }

    private async Task<string?> FindByName(Game game, CancellationToken ct)
    {
        if (await store.FindAppId(game.Name, ct) is { } appId) return appId;
        return game.FolderName is { } folder && folder != game.Name ? await store.FindAppId(folder, ct) : null;
    }

    private DateTime Now => clock.GetLocalNow().DateTime;

    private static bool NeedsCover(Game game) => game.CoverFile is null && !game.IsCoverCustom;

    private async Task<bool> Download(long gameId, string url, CancellationToken ct) =>
        await store.Download(url, ct) is { } image && SaveCover(gameId, () => files.Save(gameId, image));

    /// <summary>
    /// The file is only written if the game still lacks a cover: a cover chosen by the user meanwhile has the same file name.
    /// </summary>
    private bool SaveCover(long gameId, Func<string?> write) =>
        games.Modify(gameId, game => NeedsCover(game) ? game with { CoverFile = write() } : game);

    private bool SaveMark(long gameId, bool isAdult) =>
        games.Modify(gameId, game => game.IsNsfwDecided ? game : game with { IsNsfw = isAdult, IsNsfwDecided = true });
}
