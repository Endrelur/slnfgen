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
internal sealed record BoundaryFailure(ErrorCode Code, string Path, string Description)
{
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
            Message: $"{Description} '{ReferenceText.Shorten(Path)}' {detail}",
            Path: Path);
    }
}
