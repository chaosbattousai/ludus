namespace Ludus.Domain;

/// <summary>Keeps what Steam says about each installed game, whatever store it comes from.</summary>
public class TagService(
    IGameRepository games, IPlatformRepository platforms, ITagRepository tags, IStoreClient store, IStoreTags source, TimeProvider clock)
{
    private static readonly TimeSpan RefreshAfter = TimeSpan.FromDays(30);
    private static readonly TimeSpan RetryAfter = TimeSpan.FromHours(24);
    private static readonly TimeSpan OfflineWait = TimeSpan.FromMinutes(10);

    // No game asked twice by overlapping calls.
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTime _waitUntil = DateTime.MinValue;
    private DateTime _namesUntil = DateTime.MinValue;
    private string? _namesLanguage;

    /// <param name="language">The name that Steam gives to the language of the names of its tags.</param>
    /// <returns>True when the tags of a game changed.</returns>
    public async Task<bool> FillMissing(string language, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            if (Now < _waitUntil) return false;
            var changed = await AskForGames(ct);
            await AskForNames(language, ct);
            return changed;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<bool> AskForGames(CancellationToken ct)
    {
        var known = tags.SteamTagsOfGames().ToDictionary(g => g.GameId);
        var due = games.List().Where(g => g.IsInstalled && IsDue(known.GetValueOrDefault(g.Id))).ToList();
        if (due.Count == 0) return false;

        var steamId = platforms.List().FirstOrDefault(p => p.Code == Platforms.Steam)?.Id;
        var appIds = new Dictionary<long, string>();
        foreach (var game in due)
        {
            // What Steam did not report is looked up by name.
            var appId = game.IsDetected && game.PlatformId == steamId ? game.ExternalId : await store.FindAppId(game, ct);
            if (appId is not null) appIds[game.Id] = appId;
        }

        var answer = appIds.Count > 0 ? await source.GetTags([.. appIds.Values.Distinct()], ct) : null;
        // A game that Steam does not know looks the same as being offline, so without any game something else is asked.
        if (answer is null && (appIds.Count > 0 || await source.GetNames("english", ct) is null))
        {
            _waitUntil = Now + OfflineWait;
            return false;
        }

        var changed = false;
        foreach (var game in due)
        {
            var before = known.GetValueOrDefault(game.Id)?.SteamTagIds ?? [];
            var found = appIds.TryGetValue(game.Id, out var appId) ? answer?.GetValueOrDefault(appId) : null;
            // One that Steam no longer sells keeps the ones it had.
            var now = found is { Count: > 0 } ? found : before;
            // The search says the same for a game that it does not know as when it fails, so that one is asked again tomorrow.
            var askedAt = appId is null && now.Count > 0 ? Now - RefreshAfter + RetryAfter : Now;
            tags.SaveSteamTags(new GameSteamTags(game.Id, askedAt, now));
            changed |= !now.SequenceEqual(before);
        }

        return changed;
    }

    /// <summary>Steam may use some tags that it does not name, so an answer is good for a day.</summary>
    private async Task AskForNames(string language, CancellationToken ct)
    {
        if (language == _namesLanguage && Now < _namesUntil) return;
        var known = tags.SteamTags(language).Select(t => t.Id).ToHashSet();
        if (known.Count > 0 && tags.SteamTagsOfGames().SelectMany(g => g.SteamTagIds).All(known.Contains)) return;
        var names = await source.GetNames(language, ct);
        (_namesLanguage, _namesUntil) = (language, Now + (names is null ? OfflineWait : RetryAfter));
        if (names is { Count: > 0 }) tags.SaveSteamTags(language, names);
    }

    private bool IsDue(GameSteamTags? last) => last is null || Now - last.AskedAt >= (last.SteamTagIds.Count > 0 ? RefreshAfter : RetryAfter);

    private DateTime Now => clock.GetLocalNow().DateTime;
}
