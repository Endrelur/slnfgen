namespace SlnfGen.Domain.Results;

/// <summary>
/// Names the category of a failure so the Cli can map it to an exit code without parsing messages.
/// </summary>
public enum ErrorCode
{
    /// <summary>
    /// The configuration file does not exist.
    /// </summary>
    ConfigNotFound,

    /// <summary>
    /// The configuration file exists but is not valid.
    /// </summary>
    ConfigInvalid,

    /// <summary>
    /// The solution file does not exist.
    /// </summary>
    SolutionNotFound,

    /// <summary>
    /// The solution file exists but cannot be read or parsed.
    /// </summary>
    SolutionUnreadable,

    /// <summary>
    /// A project file cannot be read or parsed.
    /// </summary>
    ProjectUnreadable,

    /// <summary>
    /// A filter file that was expected to exist is missing.
    /// </summary>
    FilterNotFound,

    /// <summary>
    /// A filter file exists but is not valid JSON or does not have the shape of a solution filter.
    /// </summary>
    FilterUnreadable,

    /// <summary>
    /// A generated filter file could not be written.
    /// </summary>
    OutputWriteFailed,

    /// <summary>
    /// The caller passed a value that the operation cannot accept.
    /// </summary>
    InvalidArgument,

    /// <summary>
    /// An unexpected condition occurred that no more specific category describes.
    /// </summary>
    Unexpected,

    /// <summary>
    /// The user cancelled the run before it finished.
    /// </summary>
    Cancelled,
}
