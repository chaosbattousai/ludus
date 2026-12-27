using Ludus.Domain;

namespace Ludus.App.Controllers;

/// <summary>The texts that tell installers and tools from the program of a game.</summary>
public class ExclusionsController(IExcludedProgramRepository excluded, ILibrarySync sync, Action<Exception> logError) : LibraryEditor(sync, logError)
{
    public IReadOnlyList<ExcludedProgram> List() => excluded.List();

    /// <param name="id">Null for a new one.</param>
    /// <returns>The message to show, or null when it went well.</returns>
    public string? Save(long? id, string text)
    {
        var clean = text.Trim();
        if (EditRules.CheckExcludedText(clean, id, excluded.List()) is { } wrong) return wrong;

        if (id is { } known) excluded.Update(new ExcludedProgram(known, clean));
        else excluded.Add(new ExcludedProgram(0, clean));
        AnnounceAndSync();
        return null;
    }

    public void Delete(long id)
    {
        excluded.Delete(id);
        AnnounceAndSync();
    }
}
