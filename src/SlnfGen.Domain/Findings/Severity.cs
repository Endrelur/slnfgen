namespace SlnfGen.Domain.Findings;

/// <summary>
/// How serious a finding is, which decides whether it changes the exit code.
/// </summary>
public enum Severity
{
    /// <summary>
    /// Information that does not indicate a problem.
    /// </summary>
    Info,

    /// <summary>
    /// A problem that generation works around, such as an unmatched pattern or an unresolved reference.
    /// </summary>
    Warning,

    /// <summary>
    /// A problem that makes the result incomplete or wrong.
    /// </summary>
    Error,
}
