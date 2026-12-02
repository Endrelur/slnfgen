using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Infrastructure.ErrorMapping;

/// <summary>
/// Describes what an adapter was doing with a file when an exception escaped, so that the error names the file and the
/// kind of failure.
/// </summary>
/// <param name="Code">The category of the failure to report.</param>
/// <param name="Path">The file or folder the operation works on.</param>
/// <param name="Description">What the file is, such as "Config file", used at the start of the message.</param>
/// <param name="Disclosure">How much the failure may say about the file.</param>
/// <param name="DisplayPath">The path as the message shows it, or null to show the path made short.</param>
internal sealed record BoundaryFailure(
    ErrorCode Code,
    string Path,
    string Description,
    FailureDisclosure Disclosure = FailureDisclosure.Full,
    string? DisplayPath = null)
{
    /// <summary>
    /// The detail that replaces every specific one for a file outside the solution. It names the path and nothing else.
    /// </summary>
    public const string GenericDetail = "could not be read.";

    /// <summary>
    /// Gets whether the detail of an XML error must be cut to its line and position, which is true for every imported file.
    /// </summary>
    public bool RedactsXmlDetail => Disclosure != FailureDisclosure.Full;

    /// <summary>
    /// Gets whether every detail must be the generic phrase, which is true for an imported file outside the solution.
    /// </summary>
    public bool RedactsDetail => Disclosure == FailureDisclosure.ImportedOutside;

    /// <summary>
    /// Gets the detail to report: the specific text, or the generic phrase when the file must not be described.
    /// </summary>
    /// <param name="specific">The specific text, written so that it follows the path.</param>
    /// <returns>The text to report.</returns>
    public string DetailOr(string specific)
    {
        return RedactsDetail ? GenericDetail : specific;
    }

    /// <summary>
    /// Creates a failed result for this file. The message starts with the description and the path, then the detail.
    /// </summary>
    /// <typeparam name="T">The type the result would have carried.</typeparam>
    /// <param name="detail">What went wrong, written so that it follows the path, such as "is not a regular file".</param>
    /// <returns>A failed result with this failure's code and path.</returns>
    public Result<T> Fail<T>(string detail)
    {
        return Result.Failure<T>(ErrorFor(detail));
    }

    /// <summary>
    /// Creates the error for this file, with the same message and code that <see cref="Fail{T}"/> reports. It is for
    /// results that are not typed, so a reader can report a failure in a method that returns no value.
    /// </summary>
    /// <param name="detail">What went wrong, written so that it follows the path, such as "is not a regular file".</param>
    /// <returns>The error with this failure's code and path.</returns>
    public Error ErrorFor(string detail)
    {
        return new Error(
            Code: Code,
            Message: $"{Description} '{DisplayPath ?? ReferenceText.Shorten(Path)}' {detail}",
            Path: Path);
    }
}
