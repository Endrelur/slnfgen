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
        return console.Progress()
            .Columns(CreateColumns())
            .Start(context => RunInside(context, label, work));
    }

    private TResult RunInside<TResult>(Spectre.Console.ProgressContext context, string label, Func<TResult> work)
    {
        Spectre.Console.ProgressTask waitingTask = context.AddTask(label, autoStart: true, maxValue: 1);
        waitingTask.IsIndeterminate = true;
        var liveReporter = new ConsoleProgressReporter(context, waitingTask);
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
