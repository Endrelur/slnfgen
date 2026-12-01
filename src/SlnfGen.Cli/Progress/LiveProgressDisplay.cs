using Spectre.Console;

namespace SlnfGen.Cli.Progress;

/// <summary>
/// Shows one live progress display for a whole run. It starts with a spinner for the wait before the first phase, then
/// shows a progress bar for each phase the use case reports. Spectre cannot nest live displays, so the run uses this one.
/// </summary>
internal sealed class LiveProgressDisplay(IAnsiConsole console, ISwitchableProgressReporter reporter)
{
    /// <summary>
    /// Runs the work inside the live display and returns what the work returned.
    /// </summary>
    /// <typeparam name="TResult">The type the work returns.</typeparam>
    /// <param name="label">What the work is, shown by the spinner until the first phase starts.</param>
    /// <param name="work">The use case call.</param>
    /// <returns>The value that the work returned.</returns>
    public TResult Run<TResult>(string label, Func<TResult> work)
    {
        // Spectre's refresh thread can outlive the display it draws, so the redraws are done by ProgressRefreshLoop.
        Spectre.Console.Progress progress = console.Progress()
            .AutoRefresh(enabled: false)
            .Columns(CreateColumns());
        return progress.Start(context => RunInside(context, progress.RefreshRate, label, work));
    }

    private TResult RunInside<TResult>(ProgressContext context, TimeSpan refreshRate, string label, Func<TResult> work)
    {
        ProgressTask waitingTask = context.AddTask(label, autoStart: true, maxValue: 1);
        waitingTask.IsIndeterminate = true;
        var liveReporter = new ConsoleProgressReporter(context, waitingTask);
        using var stopRedraws = new ManualResetEventSlim(initialState: false);
        using var redraws = new ProgressRefreshLoop(context, refreshRate, stopRedraws);
        try
        {
            return reporter.RunAttached(liveReporter, work);
        }
        finally
        {
            liveReporter.Finish();
        }
    }

    private static ProgressColumn[] CreateColumns()
    {
        return
        [
            new SpinnerColumn(),
            new TaskDescriptionColumn(),
            new ProgressBarColumn(),
            new PercentageColumn(),
            new ElapsedTimeColumn(),
        ];
    }
}
