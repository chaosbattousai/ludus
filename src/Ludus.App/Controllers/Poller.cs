namespace Ludus.App.Controllers;

/// <summary>Repeats something out of the thread of the views.</summary>
public static class Poller
{
    /// <param name="step">False when there is nothing left to do.</param>
    public static Task Run(TimeSpan interval, Func<bool> step, Action<Exception> logError) => Task.Run(async () =>
    {
        try
        {
            while (step()) await Task.Delay(interval);
        }
        catch (Exception ex)
        {
            logError(ex);
        }
    });
}
