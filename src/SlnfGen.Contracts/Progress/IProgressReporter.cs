namespace SlnfGen.Contracts.Progress;

/// <summary>
/// Receives progress from long running phases so that the user sees the work advance.
/// </summary>
public interface IProgressReporter
{
    /// <summary>
    /// Starts a phase with a known amount of work.
    /// </summary>
    /// <param name="phase">A short name for the phase, such as the work being done.</param>
    /// <param name="total">The number of steps the phase will report.</param>
    void Start(string phase, int total);

    /// <summary>
    /// Reports that one step of the current phase is done.
    /// </summary>
    void Advance();

    /// <summary>
    /// Reports that the current phase has finished.
    /// </summary>
    void Complete();
}
