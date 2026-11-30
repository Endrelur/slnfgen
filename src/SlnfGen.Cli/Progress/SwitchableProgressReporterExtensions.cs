using SlnfGen.Contracts.Progress;

namespace SlnfGen.Cli.Progress;

/// <summary>
/// Runs a use case call with a display attached, so that the attach and detach pair is written once for every display.
/// </summary>
internal static class SwitchableProgressReporterExtensions
{
    /// <summary>
    /// Attaches the display, runs the work, and detaches the display even when the work throws.
    /// </summary>
    /// <typeparam name="TResult">The type the work returns.</typeparam>
    /// <param name="reporter">The reporter that the use case receives progress from.</param>
    /// <param name="display">The display that receives the progress while the work runs.</param>
    /// <param name="work">The use case call.</param>
    /// <returns>The value that the work returned.</returns>
    public static TResult RunAttached<TResult>(
        this ISwitchableProgressReporter reporter,
        IProgressReporter display,
        Func<TResult> work)
    {
        reporter.Attach(display);
        try
        {
            return work();
        }
        finally
        {
            reporter.Detach();
        }
    }
}
