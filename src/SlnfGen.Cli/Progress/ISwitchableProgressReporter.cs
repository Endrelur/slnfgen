using SlnfGen.Contracts.Progress;

namespace SlnfGen.Cli.Progress;

/// <summary>
/// The progress reporter that use cases receive. It forwards each report to whichever display is attached at the time, so
/// the use cases never depend on how progress is shown.
/// </summary>
internal interface ISwitchableProgressReporter : IProgressReporter
{
    /// <summary>
    /// Sends the reports of the use case to a display until it is detached.
    /// </summary>
    /// <param name="reporter">The display that receives the reports.</param>
    void Attach(IProgressReporter reporter);

    /// <summary>
    /// Stops sending reports to the attached display.
    /// </summary>
    void Detach();
}
