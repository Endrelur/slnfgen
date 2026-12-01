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

    /// <summary>
    /// The release server could not be reached, refused the request, or sent a response that could not be used.
    /// </summary>
    UpdateFeedUnreachable,

    /// <summary>
    /// The release has no archive for this platform or no checksum entry for it, or the requested version does not exist.
    /// </summary>
    UpdateAssetMissing,

    /// <summary>
    /// The downloaded archive does not match the SHA-256 digest that the release lists for it.
    /// </summary>
    UpdateChecksumMismatch,

    /// <summary>
    /// The running executable is not a self-contained release binary, so it cannot replace itself.
    /// </summary>
    UpdateNotSelfContained,

    /// <summary>
    /// The folder of the executable does not accept new files, so the executable cannot be replaced.
    /// </summary>
    UpdateNotWritable,

    /// <summary>
    /// The new executable could not be moved into place, and the original executable was kept.
    /// </summary>
    UpdateReplaceFailed,

    /// <summary>
    /// The platform has no release build of slnfgen.
    /// </summary>
    UpdateUnsupportedPlatform,

    /// <summary>
    /// The downloaded archive does not hold a valid slnfgen executable, or it breaks the size or path rules.
    /// </summary>
    UpdateArchiveInvalid,

    /// <summary>
    /// The release metadata is malformed, or its archives disagree about the version.
    /// </summary>
    UpdateFeedInvalid,
}
