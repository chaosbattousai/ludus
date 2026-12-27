using System.Runtime.ExceptionServices;

namespace Ludus.Tests;

/// <summary>The windows need a thread of their own kind.</summary>
internal static class OnScreenThread
{
    public static void Run(Action test)
    {
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                test();
            }
            catch (Exception ex)
            {
                error = ExceptionDispatchInfo.Capture(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        error?.Throw();
    }
}
