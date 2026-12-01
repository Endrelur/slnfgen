using SlnfGen.Domain.Releases;
using SlnfGen.Domain.Results;
using SlnfGen.Domain.Versions;

namespace SlnfGen.Application.Update;

/// <summary>
/// Creates the failures of an update, with the messages that tell the user what happened and what to do.
/// </summary>
internal static class UpdateErrors
{
    /// <summary>
    /// Creates the failure for a release that has no archive for the platform.
    /// </summary>
    /// <param name="platform">The platform of this machine.</param>
    /// <param name="requested">The version the user asked for, or null for the latest stable release.</param>
    /// <returns>The failure.</returns>
    public static Error AssetMissing(ReleasePlatform platform, SemanticVersion? requested)
    {
        string message = requested is null
            ? $"The latest release lists no archive for {platform.RuntimeIdentifier}. Check the release page, or try again later."
            : $"Release {requested} lists no archive for {platform.RuntimeIdentifier}.";
        return new Error(Code: ErrorCode.UpdateAssetMissing, Message: message, Path: null);
    }

    /// <summary>
    /// Creates the failure for release metadata that cannot be used.
    /// </summary>
    /// <param name="message">What is wrong with the metadata.</param>
    /// <returns>The failure.</returns>
    public static Error FeedInvalid(string message)
    {
        return new Error(Code: ErrorCode.UpdateFeedInvalid, Message: message, Path: null);
    }

    /// <summary>
    /// Creates the failure for a download whose digest is not the one the release lists.
    /// </summary>
    /// <param name="fileName">The archive that did not match.</param>
    /// <returns>The failure.</returns>
    public static Error ChecksumMismatch(string fileName)
    {
        return new Error(
            Code: ErrorCode.UpdateChecksumMismatch,
            Message: $"The download of {fileName} does not match its SHA-256 digest in SHA256SUMS. Nothing was changed. Try again. If it repeats, report it, because the release may be damaged.",
            Path: null);
    }
}
