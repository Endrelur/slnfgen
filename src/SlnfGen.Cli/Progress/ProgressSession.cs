using SlnfGen.Cli.Host;
using Spectre.Console;

namespace SlnfGen.Cli.Progress;

/// <summary>
/// Chooses how a use case call shows its progress: a live display when the console allows animation, and plain lines
/// otherwise. Either way the use case reports to the same reporter, so it never knows which one is in use.
/// </summary>
internal sealed class ProgressSession(
    IAnsiConsole console,
    IConsoleCapabilities capabilities,
    ISwitchableProgressReporter reporter) : IProgressSession
{
    /// <summary>
    /// Runs the work and shows its progress for the duration of the call.
    /// </summary>
    /// <typeparam name="TResult">The type the work returns.</typeparam>
    /// <param name="options">Decides between a live display and plain lines.</param>
    /// <param name="label">What the work is, shown while it has not yet reported a phase.</param>
    /// <param name="work">The use case call.</param>
    /// <returns>The value that the work returned.</returns>
    public TResult Run<TResult>(ProgressOptions options, string label, Func<TResult> work)
    {
        bool animate = capabilities.AllowsAnimation(
            noAnimationFlag: options.NoAnimationFlag,
            jsonOutput: options.JsonOutput,
            quiet: options.Quiet);
        if (animate)
        {
            var liveDisplay = new LiveProgressDisplay(console, reporter);
            return liveDisplay.Run(label, work);
        }

        var plainReporter = new PlainProgressReporter(console, options.Verbose);
        return reporter.RunAttached(plainReporter, work);
    }
}
