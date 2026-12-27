using Ludus.Domain;

namespace Ludus.App.Controllers;

public record GameRow(Game Game, string PlatformName);

public enum CoverChoice { Keep, Automatic, Image }

/// <summary>A game as the form has it.</summary>
/// <param name="Id">Null for a new one.</param>
public record GameDraft(
    long? Id, string Name, string Target, string? Arguments, long PlatformId, bool IsNsfw, bool IsHidden, CoverChoice Cover, string? ImagePath)
{
    /// <summary>The mark when the form was opened: only a change made in the form is saved.</summary>
    public bool WasNsfw { get; init; }

    /// <summary>The image of <see cref="CoverChoice.Image"/> when it came from a link instead of a file.</summary>
    public byte[]? ImageData { get; init; }

    /// <summary>What it opened when the form was opened: a scan may have changed it since.</summary>
    public string? WasTarget { get; init; }
}

/// <summary>Create, edit and delete games. Saving and deleting return the message to show, or null when it went well.</summary>
/// <param name="isUnlocked">Whether NSFW games may be named and their mark removed.</param>
public class GamesController(
    IGameRepository games, IPlatformRepository platforms, ICoverFiles covers, IImageLinks links, Func<bool> isUnlocked, ILibrarySync sync, Action<Exception> logError)
    : LibraryEditor(sync, logError)
{
    public IReadOnlyList<GameRow> List()
    {
        var names = platforms.List().ToDictionary(p => p.Id, p => p.Name);
        return GameFilter.ForSettings(games.List(), isUnlocked()).Select(g => new GameRow(g, names[g.PlatformId])).ToList();
    }

    public IReadOnlyList<Platform> ListPlatforms() => platforms.List();

    public string? CoverPath(Game game) => game.CoverFile is { } file ? covers.PathOf(file) : null;

    /// <summary>Steam decides what its games open; for the rest it can be corrected.</summary>
    /// <param name="game">Null for a new one.</param>
    public bool CanEditProgram(Game? game) => game is not { IsDetected: true } || platforms.Get(game.PlatformId)?.Code != Platforms.Steam;

    public const string NoImageInLink = "No se encontró una imagen en ese enlace.";

    /// <returns>Null when the link gives no image.</returns>
    public Task<byte[]?> FetchImage(string link, CancellationToken ct) => links.Fetch(link, ct);

    public GameDraft New() => new(null, "", "", null, platforms.List().First(p => p.Code == Platforms.None).Id, false, false, CoverChoice.Keep, null);

    public GameDraft Edit(Game game) =>
        new(game.Id, game.Name, game.LaunchTarget, game.LaunchArguments, game.PlatformId, game.IsNsfw, game.IsHidden, CoverChoice.Keep, null)
        {
            WasNsfw = game.IsNsfw,
            WasTarget = game.LaunchTarget
        };

    public string? Save(GameDraft edited)
    {
        var draft = edited with
        {
            Name = edited.Name.Trim(),
            // Explorer copies a path with quotes.
            Target = edited.Target.Trim().Trim('"'),
            Arguments = string.IsNullOrWhiteSpace(edited.Arguments) ? null : edited.Arguments.Trim()
        };
        var error = draft.Id is { } id ? Update(id, draft) : Add(draft);
        if (error is null) AnnounceAndSync();
        return error;
    }

    public string? Delete(long id)
    {
        if (games.Get(id) is not { } game) return null;
        if (!DeletionRules.CanDelete(game)) return "Está instalado; ocúltalo.";
        games.Delete(id);
        if (game.CoverFile is { } file) covers.Delete(file);
        Announce();
        return null;
    }

    private static string? Check(GameDraft draft) =>
        draft.Name.Length == 0 ? EditRules.NameMissing : EditRules.CheckTarget(draft.Target, File.Exists);

    private string? Add(GameDraft draft)
    {
        if (Check(draft) is { } wrong) return wrong;

        // Marked from the first moment, so that no step in between can list it.
        var id = games.Add(new Game(
            0, draft.PlatformId, null, null, draft.Name, true, draft.Target, draft.Arguments, null, false, null, null,
            true, draft.IsHidden, draft.IsNsfw, true, false, false, null));
        string? error = null;
        games.Modify(id, game => ApplyCover(game, draft, ref error));
        // The image is named after the game, so the game had to exist to try it.
        if (error is not null) games.Delete(id);
        return error;
    }

    private string? Update(long id, GameDraft draft)
    {
        string? error = null;
        games.Modify(id, game =>
        {
            var hasEditableProgram = game.IsDetected && CanEditProgram(game);
            var hasNewProgram = hasEditableProgram && draft.Target != draft.WasTarget;
            error = !game.IsDetected ? Check(draft)
                : hasNewProgram && draft.Target.Length > 0 ? EditRules.CheckTarget(draft.Target, File.Exists)
                : null;
            var isNsfw = draft.IsNsfw == draft.WasNsfw ? game.IsNsfw : draft.IsNsfw;
            if (error is null && game.IsNsfw && !isNsfw && !isUnlocked()) error = GeneralController.PinNeeded;
            if (error is not null) return game;

            var edited = game.IsDetected ? ApplyToDetected(game, draft, isNsfw) : ApplyToManual(game, draft, isNsfw);
            if (hasEditableProgram) edited = ApplyProgram(edited, draft, hasNewProgram);
            // Without an id of the store it is looked up by name, and it may know the new one.
            if (hasEditableProgram && edited.Name != game.Name) edited = edited with { StoreAttemptedAt = null };
            var changed = ApplyCover(edited, draft, ref error);
            return error is null ? changed with { IsHidden = draft.IsHidden } : game;
        });
        return error;
    }

    /// <summary>Leaving the program empty makes the next scan search for it.</summary>
    private static Game ApplyProgram(Game game, GameDraft draft, bool isNew) => game with
    {
        LaunchTarget = isNew ? draft.Target : game.LaunchTarget,
        IsTargetCustom = isNew ? draft.Target.Length > 0 : game.IsTargetCustom,
        LaunchArguments = draft.Arguments
    };

    /// <summary>The store decides what is opened; an empty name gives back the one of the store.</summary>
    private static Game ApplyToDetected(Game game, GameDraft draft, bool isNsfw)
    {
        var named = draft.Name.Length == 0 ? game with { IsNameCustom = false }
            : draft.Name != game.Name ? game with { Name = draft.Name, IsNameCustom = true }
            : game;
        return isNsfw == game.IsNsfw ? named : named with { IsNsfw = isNsfw, IsNsfwDecided = true };
    }

    private static Game ApplyToManual(Game game, GameDraft draft, bool isNsfw) => game with
    {
        Name = draft.Name,
        LaunchTarget = draft.Target,
        LaunchArguments = draft.Arguments,
        PlatformId = draft.PlatformId,
        IsNsfw = isNsfw,
        // With another name the store may know it now.
        StoreAttemptedAt = draft.Name == game.Name ? game.StoreAttemptedAt : null
    };

    private Game ApplyCover(Game game, GameDraft draft, ref string? error)
    {
        if (draft.Cover == CoverChoice.Automatic)
        {
            if (game.CoverFile is { } old) covers.Delete(old);
            return game with { CoverFile = null, IsCoverCustom = false, StoreAttemptedAt = null };
        }

        if (draft.Cover != CoverChoice.Image) return game;
        var saved = draft.ImageData is { } image ? covers.Save(game.Id, image) : covers.Import(game.Id, draft.ImagePath!);
        if (saved is { } file) return game with { CoverFile = file, IsCoverCustom = true };
        error = "Usa una imagen JPG o PNG de hasta 10 MB.";
        return game;
    }
}
