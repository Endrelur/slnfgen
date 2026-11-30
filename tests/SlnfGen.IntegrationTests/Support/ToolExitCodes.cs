namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The exit codes of the CLI that the integration tests expect. The tool documents them in the generate spec.
/// </summary>
internal static class ToolExitCodes
{
    /// <summary>
    /// The run succeeded.
    /// </summary>
    public const int Success = 0;

    /// <summary>
    /// The check found a filter that differs from disk.
    /// </summary>
    public const int Drift = 1;

    /// <summary>
    /// The doctor found at least one error.
    /// </summary>
    public const int DoctorErrors = 3;
}
