namespace SlnfGen.Cli.Timing;

/// <summary>
/// Receives the duration of a use case run from the timing decorators.
/// </summary>
internal interface IRunTimingRecorder
{
    /// <summary>
    /// Stores the duration of the run that just finished.
    /// </summary>
    /// <param name="elapsed">The time the run took.</param>
    void Record(TimeSpan elapsed);
}
