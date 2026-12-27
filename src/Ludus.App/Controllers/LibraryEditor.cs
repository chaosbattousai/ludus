using Ludus.Domain;

namespace Ludus.App.Controllers;

/// <summary>What the controllers of games, folders and platforms share: telling about a change and reading the stores again.</summary>
public abstract class LibraryEditor(ILibrarySync sync, Action<Exception> logError)
{
    /// <summary>Raised in the thread that made the change, and again when the stores answered.</summary>
    public event Action? Changed;

    protected void Announce() => Changed?.Invoke();

    protected async void AnnounceAndSync()
    {
        Announce();
        try
        {
            await sync.Run(() => { });
            Announce();
        }
        catch (Exception ex)
        {
            logError(ex);
        }
    }
}
