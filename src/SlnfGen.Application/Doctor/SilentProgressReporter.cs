using SlnfGen.Contracts.Progress;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Discards progress reports, so that doctor can load solutions with the same loading code as generate without
/// drawing a progress bar.
/// </summary>
internal sealed class SilentProgressReporter : IProgressReporter
{
    /// <summary>
    /// Ignores the start of a phase.
    /// </summary>
    /// <param name="phase">The name of the phase.</param>
    /// <param name="total">The number of steps the phase reports.</param>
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
