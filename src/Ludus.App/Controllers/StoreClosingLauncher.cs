using Ludus.Domain;

namespace Ludus.App.Controllers;

public interface IGameProcesses
{
    /// <summary>Whether a program inside that folder is running.</summary>
    bool IsRunning(string folder);
}

public interface IStoreWindows
{
    /// <param name="program">File name of the program of the store.</param>
    bool IsOpen(string program);

    /// <summary>The same as the X of the window, without waiting for it.</summary>
    void Close(string program);
}

/// <summary>Opens a game and, when it ends, closes the window that its store puts on the screen.</summary>
/// <param name="storePrograms">File name of the program that owns the window, by code of platform.</param>
/// <param name="poll">Repeats a step until it returns false.</param>
public class StoreClosingLauncher(
    IGameLauncher inner, ISettingsRepository settings, ILibraryFolderRepository folders, IPlatformRepository platforms,
    IGameProcesses processes, IStoreWindows windows, IReadOnlyDictionary<string, string> storePrograms, TimeProvider clock,
    Action<Func<bool>> poll, Action<Exception> logError) : IGameLauncher
{
    // The one in progress. It ends in the thread of the steps.
    private StoreWindowWatch? _watch;

    public bool Launch(Game game)
    {
        var target = Prepare(game);
        if (!inner.Launch(game)) return false;
        if (target is { } store) Watch(store.Folder, store.Program);
        return true;
    }

    /// <summary>Watches again a game that was already running when Ludus opened, because it was closed in the middle.</summary>
    public void Resume(IEnumerable<Game> games)
    {
        try
        {
            if (!settings.Get().CloseStoreWindow) return;

            foreach (var game in games)
            {
                if (TargetOf(game) is not { } store || !processes.IsRunning(store.Folder)) continue;
                Watch(store.Folder, store.Program);
                return;
            }
        }
        catch (Exception ex)
        {
            // Ludus must open anyway.
            logError(ex);
        }
    }

    private void Watch(string folder, string program)
    {
        var watch = new StoreWindowWatch(clock.GetUtcNow());
        Volatile.Write(ref _watch, watch);
        poll(() => Step(watch, folder, program));
    }

    /// <returns>What to watch, or null when nothing has to be closed.</returns>
    private (string Folder, string Program)? Prepare(Game game)
    {
        try
        {
            if (TargetOf(game) is not { } target || !settings.Get().CloseStoreWindow) return null;

            // A window that shows up while another game is being watched is not one that the user keeps open.
            var isKeptOpen = Volatile.Read(ref _watch) is null && windows.IsOpen(target.Program);
            return isKeptOpen ? null : target;
        }
        catch (Exception ex)
        {
            // The game matters more than the window.
            logError(ex);
            return null;
        }
    }

    /// <returns>False when the watch is over.</returns>
    private bool Step(StoreWindowWatch watch, string folder, string program)
    {
        if (Volatile.Read(ref _watch) != watch) return false;

        var goesOn = false;
        try
        {
            bool running;
            try
            {
                running = processes.IsRunning(folder);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // A missing observation says nothing about whether the game ended.
                goesOn = true;
                return true;
            }
            var step = watch.Next(running, windows.IsOpen(program), clock.GetUtcNow());
            goesOn = step != StoreWindowStep.Stop && (step != StoreWindowStep.Close || settings.Get().CloseStoreWindow);
            if (goesOn && step == StoreWindowStep.Close) windows.Close(program);
            return goesOn;
        }
        finally
        {
            if (!goesOn) Interlocked.CompareExchange(ref _watch, null, watch);
        }
    }

    /// <returns>Null for a game whose store leaves no window, or whose folder is not known.</returns>
    private (string Folder, string Program)? TargetOf(Game game) =>
        ProgramOf(game) is { } program && FolderOf(game) is { } folder ? (folder, program) : null;

    private string? ProgramOf(Game game) =>
        platforms.Get(game.PlatformId) is { } platform ? storePrograms.GetValueOrDefault(platform.Code) : null;

    private string? FolderOf(Game game) =>
        game is { LibraryFolderId: { } id, FolderName: { } name } && folders.Get(id) is { } library ? Path.Combine(library.Path, name) : null;
}
