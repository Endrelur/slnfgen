using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Filters;

/// <summary>
/// The disk boundary for filter files, so generation and doctor can run without disk.
/// </summary>
public interface IFilterStore
{
    /// <summary>
    /// Reads an existing filter file.
    /// </summary>
    /// <param name="slnfPath">The path of the filter file.</param>
    /// <returns>The filter, or an <see cref="ErrorCode.FilterNotFound"/> failure when the file is missing.</returns>
    Result<SolutionFilter> Read(string slnfPath);

    /// <summary>
    /// Writes a filter file, replacing the file atomically and skipping the write when the content is unchanged.
    /// </summary>
    /// <param name="slnfPath">The path of the filter file. Missing folders are created.</param>
    /// <param name="filter">The filter to write. Its solution path must already be relative to the filter file.</param>
    /// <returns>Whether the file was written or was already up to date.</returns>
    Result<WriteOutcome> Write(string slnfPath, SolutionFilter filter);
}
