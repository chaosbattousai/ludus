namespace Ludus.Domain;

public interface ILibrarySync
{
    /// <param name="onChange">Called, from another thread, each time there is something new to show.</param>
    Task Run(Action onChange);
}

/// <summary>Reads the stores and then gets what the games lack, away from the caller's thread.</summary>
public class LibrarySync(LibraryService library, CoverService covers, TagService tags) : ILibrarySync
{
    public Task Run(Action onChange) => Task.Run(async () =>
    {
        if (library.Refresh()) onChange();
        await covers.FillMissing(CancellationToken.None, onChange);
        // After the NSFW marks, which come with the covers.
        if (await tags.FillMissing(Texts.Get("language.steam"), CancellationToken.None)) onChange();
    });
}
