using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;

namespace SlnfGen.Infrastructure.Filters;

/// <summary>
/// Tells whether a filter file on disk already holds the bytes that would be written, so that an unchanged file is not
/// rewritten. A device, a named pipe or a folder at the path is refused, because it is never replaced.
/// </summary>
internal static class ExistingFileContent
{
    private const string FileDescription = "Filter file";

    /// <summary>
    /// Compares the file at a path with the bytes that would be written there.
    /// </summary>
    /// <param name="fullPath">The full path of the filter file.</param>
    /// <param name="content">The bytes that would be written.</param>
    /// <returns>True when the file holds exactly the same bytes, false when it differs or is a regular file that cannot be
    /// read (it is then replaced), or the output failure when the path is not a regular file.</returns>
    public static Result<bool> Matches(string fullPath, byte[] content)
    {
        Result targetCheck = FilterTargetGuard.RequireRegularOrMissing(fullPath);
        if (targetCheck.IsFailure)
        {
            targetCheck.TryGetError(out Error targetError);
            return Result.Failure<bool>(targetError);
        }

        // A regular file that is too large or not valid is replaced, and the reader reports why when it reads the filter.
        BoundaryFailure failure = new(ErrorCode.OutputWriteFailed, fullPath, FileDescription);
        Result<byte[]> existing = BoundedFileReader.ReadBytes(fullPath, FileSizeLimits.ConfigAndFilterBytes, failure);
        return Result.Success(existing.TryGetValue(out byte[]? existingBytes) && existingBytes.AsSpan().SequenceEqual(content));
    }
}
