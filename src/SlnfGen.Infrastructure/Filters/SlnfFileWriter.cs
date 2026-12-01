using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;

namespace SlnfGen.Infrastructure.Filters;

/// <summary>
/// Writes a filter file, skipping the write when the file already holds the same bytes, and otherwise replacing it
/// atomically in a folder that is created when missing.
/// </summary>
internal static class SlnfFileWriter
{
    private const string FileDescription = "Filter file";

    /// <summary>
    /// Writes a filter file at a full path.
    /// </summary>
    /// <param name="fullPath">The full path of the filter file.</param>
    /// <param name="filter">The filter to write.</param>
    /// <returns>Whether the file was written or was already up to date, or a write failure.</returns>
    public static Result<WriteOutcome> Write(string fullPath, SolutionFilter filter)
    {
        byte[] content = SlnfDocumentFormat.Serialise(filter);
        if (ExistingFileContent.Matches(fullPath, content))
        {
            return Result.Success(WriteOutcome.Unchanged);
        }

        BoundaryFailure failure = new(ErrorCode.OutputWriteFailed, fullPath, FileDescription);
        string directory = Path.GetDirectoryName(fullPath)!;
        Result written = BoundaryGuard.RunAction(failure, () => Directory.CreateDirectory(directory))
            .Bind(() => AtomicFileWriter.Replace(fullPath, content));
        return written.Match(
            onSuccess: () => Result.Success(WriteOutcome.Written),
            onFailure: error => Result.Failure<WriteOutcome>(error));
    }
}
