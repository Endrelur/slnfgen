
using SlnfGen.Cli.Rendering.Text;
using SlnfGen.Contracts.Progress;
using Spectre.Console;

namespace SlnfGen.Cli.Progress;

/// <summary>
/// Prints phase progress as plain lines when verbose output is requested, and prints nothing otherwise. Worker threads may
/// call Advance, so the step count is incremented atomically.
/// </summary>
internal sealed class PlainProgressReporter(IAnsiConsole console, bool verbose) : IProgressReporter
{
    private string phase = string.Empty;
    private int total;
    private int completedSteps;

    /// <summary>
    /// Starts counting the steps of a phase and, when verbose, prints the phase with no steps done.
    /// </summary>
    /// <param name="phase">The name of the phase.</param>
    /// <param name="total">The number of steps the phase reports.</param>
    public void Start(string phase, int total)
    {
        this.phase = phase;
        this.total = total;
        completedSteps = 0;
        PrintLine();
    }

    /// <summary>
    /// Counts one completed step. Nothing is printed for each step, so that verbose output stays readable.
    /// </summary>
    public void Advance()
    {
        Interlocked.Increment(ref completedSteps);
    }

    /// <summary>
    /// Prints the phase with all of its steps done, when verbose.
    /// </summary>
    public void Complete()
    {
        PrintLine();
    }

    private void PrintLine()
    {
        if (!verbose)
        {
            return;
        }

        string counts = FormattableString.Invariant($"{completedSteps}/{total}");
        console.MarkupLine($"{TextFormatting.Escape(phase)}: {counts}");
    }
}
