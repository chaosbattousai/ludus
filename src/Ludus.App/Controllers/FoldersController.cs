using Ludus.Domain;

namespace Ludus.App.Controllers;

/// <summary>Libraries of the stores, detected or added by hand, and plain folders of games.</summary>
public class FoldersController(ILibraryFolderRepository folders, IPlatformRepository platforms, ILibrarySync sync, Action<Exception> logError)
    : LibraryEditor(sync, logError)
{
    private static string IsDetected => Texts.Get("folders.detected");

    public IReadOnlyList<LibraryFolder> List() => folders.List().OrderBy(f => f.Path, StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <param name="id">Null for a new one.</param>
    /// <returns>The message to show, or null when it went well.</returns>
    public string? Save(long? id, string path)
    {
        var clean = FolderPath.Normalize(path);
        var existing = id is { } known ? folders.Get(known) : null;
        if (existing is { IsDetected: true }) return IsDetected;

        var code = EditRules.PlatformOf(clean, Directory.Exists);
        var others = folders.List();
        // A store may use a folder that also has plain games; added by hand, it is plain from then on.
        var taken = code == Platforms.None ? others.FirstOrDefault(f => f.IsDetected && FolderPath.AreSame(f.Path, clean)) : null;
        if (EditRules.CheckFolder(clean, id, others.Where(f => f != taken).ToList(), Directory.Exists) is { } wrong) return wrong;

        if (taken is not null) folders.Delete(taken.Id);
        var saved = new LibraryFolder(0, platforms.List().First(p => p.Code == code).Id, clean, existing?.IsEnabled ?? true, false);
        if (existing?.PlatformId == saved.PlatformId)
        {
            folders.Update(saved with { Id = existing.Id });
        }
        else
        {
            // Deleting lets go of its games, which no scan of the other platform would.
            if (existing is not null) folders.Delete(existing.Id);
            folders.Add(saved);
        }

        AnnounceAndSync();
        return null;
    }

    public void SetEnabled(long id, bool isEnabled)
    {
        if (folders.Get(id) is not { } folder) return;
        folders.Update(folder with { IsEnabled = isEnabled });
        AnnounceAndSync();
    }

    public string? Delete(long id)
    {
        if (folders.Get(id) is not { } folder) return null;
        if (!DeletionRules.CanDelete(folder)) return IsDetected;
        folders.Delete(id);
        AnnounceAndSync();
        return null;
    }
}
