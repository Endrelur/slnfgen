using SlnfGen.Cli.Timing;
using Spectre.Console;

namespace SlnfGen.Cli.Rendering.Text;

/// <summary>
/// Writes the duration of the last run, shown only in verbose output, so that every text report words it the same way.
/// </summary>
internal static class ElapsedLine
{
    /// <summary>
    /// Writes the duration when verbose output is requested and a run has been timed.
    /// </summary>
    /// <param name="console">The console to write to.</param>
    /// <param name="timings">The timings of the run.</param>
    /// <param name="verbose">True when the user asked for verbose output.</param>
    public static void WriteIfVerbose(IAnsiConsole console, IRunTimings timings, bool verbose)
    {
        if (verbose && timings.LastRun is TimeSpan elapsed)
        {
            console.MarkupLine($"[dim]Completed in {TextFormatting.Elapsed(elapsed)}[/]");
        }
    }
}
