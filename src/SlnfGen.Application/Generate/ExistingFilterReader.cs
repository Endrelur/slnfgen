using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Reads the filter file already on disk, so that the diff can compare against it. A missing file is normal and is not
/// reported; a file that exists but cannot be read is reported and then treated as missing.
/// </summary>
internal sealed class ExistingFilterReader(IFilterStore filterStore)
{
    /// <summary>
    /// Reads the filter file at a path.
    /// </summary>
    /// <param name="path">The full path of the filter file.</param>
    /// <param name="findings">The list that receives a finding when the file exists but cannot be read.</param>
    /// <returns>The filter on disk, or null when there is none to compare against.</returns>
    public SolutionFilter? Read(string path, List<Finding> findings)
    {
        Result<SolutionFilter> stored = filterStore.Read(path);
        if (stored.TryGetValue(out SolutionFilter? existing))
        {
            return existing;
        }

        stored.TryGetError(out Error readError);
        if (readError.Code != ErrorCode.FilterNotFound)
        {
            findings.Add(GenerationFindings.FilterFileUnreadable(path, readError));
        }

        return null;
    }
}
