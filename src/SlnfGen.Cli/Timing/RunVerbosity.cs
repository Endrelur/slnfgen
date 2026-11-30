namespace SlnfGen.Cli.Timing;

/// <summary>
/// Holds the verbosity of the current run for the rest of the application.
/// </summary>
internal sealed class RunVerbosity : IRunVerbosity
{
    /// <summary>
    /// Gets or sets a value that is true when the user passed --verbose.
    /// </summary>
    public bool IsVerbose
    {
        get;
        set;
    }
}
