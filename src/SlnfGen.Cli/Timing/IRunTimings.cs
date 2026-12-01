namespace SlnfGen.Cli.Timing;

/// <summary>
/// Gives the duration of the most recent use case run, so that verbose output can report how long the work took.
/// </summary>
internal interface IRunTimings
{
    /// <summary>
    /// Gets the duration of the most recent run, or null when no run has been timed yet.
    /// </summary>
    TimeSpan? LastRun
    {
        get;
    }
}
