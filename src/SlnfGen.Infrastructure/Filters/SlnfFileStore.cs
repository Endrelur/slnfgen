using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;

namespace SlnfGen.Infrastructure.Filters;

/// <summary>
/// Reads and writes <c>.slnf</c> files. Writing skips files whose bytes are already right, so that unchanged filters
/// keep their timestamps and do not trigger rebuilds.
/// </summary>
internal sealed class SlnfFileStore : IFilterStore
{
    private const string FileDescription = "Filter file";

    /// <summary>
    /// Reads an existing filter file.
    /// </summary>
    /// <param name="slnfPath">The path of the filter file.</param>
    /// <returns>The filter, or a failure: not found when the file is missing, unreadable when it is not a valid filter.</returns>
    public Result<SolutionFilter> Read(string slnfPath)
    {
        BoundaryFailure pathFailure = new(ErrorCode.FilterUnreadable, slnfPath, FileDescription);
        Result<string> fullPath = BoundaryGuard.Run(pathFailure, () => Path.GetFullPath(slnfPath));
        return fullPath.Bind(SlnfFileReader.Read);
    }

    /// <summary>
    /// Writes a filter file, replacing the file atomically and skipping the write when the content is unchanged.
    /// </summary>
    /// <param name="slnfPath">The path of the filter file. Missing folders are created.</param>
    /// <param name="filter">The filter to write. Its solution path must already be relative to the filter file.</param>
    /// <returns>Whether the file was written or was already up to date.</returns>
    public Result<WriteOutcome> Write(string slnfPath, SolutionFilter filter)
    {
        BoundaryFailure pathFailure = new(ErrorCode.OutputWriteFailed, slnfPath, FileDescription);
        Result<string> fullPath = BoundaryGuard.Run(pathFailure, () => Path.GetFullPath(slnfPath));
        return fullPath.Bind(path => SlnfFileWriter.Write(path, filter));
    }
}
