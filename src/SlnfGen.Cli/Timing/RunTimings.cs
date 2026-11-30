namespace SlnfGen.Cli.Timing;

/// <summary>
/// Holds the duration of the run of this process, shared by the timing decorators that write it and the output that reads
/// it.
/// </summary>
internal sealed class RunTimings : IRunTimings, IRunTimingRecorder
{
    /// <summary>
    /// Gets the duration of the most recent run, or null when no run has been timed yet.
    /// </summary>
    public TimeSpan? LastRun
    {
        get;
        private set;
    }

    /// <summary>
    /// Stores the duration of the run that just finished.
    /// </summary>
    /// <param name="elapsed">The time the run took.</param>
    public void Record(TimeSpan elapsed)
    {
        LastRun = elapsed;
    }
}
