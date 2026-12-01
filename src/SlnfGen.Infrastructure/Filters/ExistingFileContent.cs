using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;

namespace SlnfGen.Infrastructure.Filters;

/// <summary>
/// Tells whether a filter file on disk already holds the bytes that would be written, so that an unchanged file is not
/// rewritten. The file is read through the file guard, so a device or a pipe at the path cannot block the check.
/// </summary>
internal static class ExistingFileContent
{
    private const string FileDescription = "Filter file";

    /// <summary>
    /// Compares the file at a path with the bytes that would be written there.
    /// </summary>
    /// <param name="fullPath">The full path of the filter file.</param>
    /// <param name="content">The bytes that would be written.</param>
    /// <returns>True when the file holds exactly the same bytes. False when it differs or cannot be read.</returns>
    public static bool Matches(string fullPath, byte[] content)
    {
        BoundaryFailure failure = new(ErrorCode.OutputWriteFailed, fullPath, FileDescription);

        // A file that cannot be read is treated as different. It is then rewritten, and a real problem
        // (such as a directory at the path) is reported by the write itself.
        Result<byte[]> existing = BoundedFileReader.ReadBytes(fullPath, FileSizeLimits.ConfigAndFilterBytes, failure);
        return existing.TryGetValue(out byte[]? existingBytes) && existingBytes.AsSpan().SequenceEqual(content);
    }
}
