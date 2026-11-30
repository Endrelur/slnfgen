namespace SlnfGen.Cli.Timing;

/// <summary>
/// Remembers whether the current run asked for verbose output, so that the last-resort error handler can show details
/// only when the user asked for them.
/// </summary>
internal interface IRunVerbosity
{
    /// <summary>
    /// Gets or sets a value that is true when the user passed --verbose.
    /// </summary>
    bool IsVerbose
    {
        get;
        set;
    }
}
