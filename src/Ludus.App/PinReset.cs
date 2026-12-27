using Ludus.Data;

namespace Ludus.App;

/// <summary>
/// The way out of a forgotten PIN. It works while the app is open, because the lock reads the PIN each time.
/// </summary>
public static class PinReset
{
    public const string Option = "--reset-pin";

    public static void Run(Database database)
    {
        database.Migrate();
        new PinRepository(database).Delete();
    }
}
