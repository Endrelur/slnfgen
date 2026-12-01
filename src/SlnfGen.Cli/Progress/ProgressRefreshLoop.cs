using Spectre.Console;

namespace SlnfGen.Cli.Progress;

/// <summary>
/// Redraws a progress display on a timer while the display is alive, and returns only after the last redraw has finished.
/// Spectre's own refresh thread can keep drawing after its display has ended, so the live display uses this instead.
/// </summary>
/// <param name="context">The display to redraw.</param>
/// <param name="interval">The time between two redraws.</param>
/// <param name="stopRequested">Set to end the loop. The caller owns it and disposes it after this loop is disposed.</param>
internal sealed class ProgressRefreshLoop(
    ProgressContext context,
    TimeSpan interval,
    ManualResetEventSlim stopRequested) : IDisposable
{
    // A dedicated thread, because the thread pool can be busy with the work of a --parallel run and a late redraw would
    // freeze the display.
    private readonly Task redrawing = Task.Factory.StartNew(
        () => RedrawUntilStopped(context, interval, stopRequested),
        CancellationToken.None,
        TaskCreationOptions.LongRunning,
        TaskScheduler.Default);

    /// <summary>
    /// Stops the redraws and waits until the one in progress, if any, has finished. No redraw happens after this returns.
    /// </summary>
    public void Dispose()
    {
        stopRequested.Set();
        redrawing.GetAwaiter().GetResult();
    }

    private static void RedrawUntilStopped(ProgressContext context, TimeSpan interval, ManualResetEventSlim stopRequested)
    {
        while (!stopRequested.Wait(interval))
        {
            context.Refresh();
        }
    }
}
