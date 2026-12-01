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
            findings.Add(FilterFileUnreadable(path, readError));
        }

        return null;
    }

    /// <summary>
    /// Creates the warning for a filter file that exists but cannot be read, so it is treated as missing.
    /// </summary>
    /// <param name="path">The full path of the filter file.</param>
    /// <param name="error">The failure the store returned.</param>
    /// <returns>The finding GEN004.</returns>
    private static Finding FilterFileUnreadable(string path, Error error)
    {
        return new Finding(
            Id: "GEN004",
            Severity: Severity.Warning,
            Message: $"Filter file '{path}' could not be read: {error.Message} It is treated as missing.",
            Hint: "Writing the filter replaces the file. Keep a copy if the file should not be replaced.");
    }
}
