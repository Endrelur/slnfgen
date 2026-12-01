using SlnfGen.Contracts.Progress;

namespace SlnfGen.Benchmarks.Support;

/// <summary>
/// A progress reporter that ignores every call, which is what the program does when no progress display is attached.
/// </summary>
internal sealed class NullProgress : IProgressReporter
{
    /// <summary>
    /// Ignores the start of a phase.
    /// </summary>
    /// <param name="phase">The name of the phase.</param>
    /// <param name="total">The number of steps.</param>
    public void Start(string phase, int total)
    {
    }

    /// <summary>
    /// Ignores one completed step.
    /// </summary>
    public void Advance()
    {
    }

    /// <summary>
    /// Ignores the end of a phase.
    /// </summary>
    public void Complete()
    {
    }
}
