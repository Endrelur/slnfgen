using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Compares a generated filter with the file on disk and writes it when the run is not a preview. It is the only place
/// where a filter file is read for comparison or written. A file that exists but cannot be read is reported and then
/// treated as missing.
/// </summary>
internal sealed class FilterPersister(IFilterStore filterStore, IFilterDiffer filterDiffer)
{
    /// <summary>
    /// Compares a generated filter with the file on disk, and writes it unless the run is a preview. A path that is not a
    /// regular file fails the run with the output error, in preview as well, because the file would be replaced.
    /// </summary>
    /// <param name="filter">The filter the content was generated for.</param>
    /// <param name="outputPath">The path of the filter file.</param>
    /// <param name="generated">The generated filter content.</param>
    /// <param name="selectionFindings">The findings made during selection, which are carried into the run.</param>
    /// <param name="writeMode">Whether the file is written, or only compared with disk.</param>
    /// <returns>The run of the filter, or the output failure of the target or the failure of the write.</returns>
    public Result<FilterRun> Persist(
        FilterSpec filter,
        ProjectPath outputPath,
        SolutionFilter generated,
        IReadOnlyList<Finding> selectionFindings,
        WriteMode writeMode)
    {
        var findings = selectionFindings.ToList();
        Result<SolutionFilter> stored = filterStore.Read(outputPath.Value);
        if (stored.TryGetError(out Error targetError) && targetError.Code == ErrorCode.OutputWriteFailed)
        {
            return Result.Failure<FilterRun>(targetError);
        }

        SolutionFilter? existing = ExistingFrom(stored, outputPath.Value, findings);
        FilterDiff diff = filterDiffer.Diff(existing: existing, generated: generated);

        if (writeMode == WriteMode.Preview)
        {
            return Result.Success(FilterRun.Create(filter, outputPath, generated, diff, written: null, findings));
        }

        return filterStore.Write(outputPath.Value, generated).Map(writeOutcome =>
            FilterRun.Create(filter, outputPath, generated, diff, writeOutcome, findings));
    }

    /// <summary>
    /// Gets the filter file already on disk, so that the diff can compare against it. A missing file is normal and is not
    /// reported. A file that exists but cannot be read is reported, and the failure names the path, so the message does not
    /// name it again.
    /// </summary>
    /// <param name="stored">The result of reading the filter file.</param>
    /// <param name="path">The full path of the filter file.</param>
    /// <param name="findings">The list that receives a finding when the file exists but cannot be read.</param>
    /// <returns>The filter on disk, or null when there is none to compare against.</returns>
    private static SolutionFilter? ExistingFrom(Result<SolutionFilter> stored, string path, List<Finding> findings)
    {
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
    /// <param name="error">The failure the store returned. The store names the path in its message, so it is added only
    /// when the message does not already hold it.</param>
    /// <returns>The finding GEN004.</returns>
    private static Finding FilterFileUnreadable(string path, Error error)
    {
        string reason = error.Message.Contains(path, StringComparison.Ordinal)
            ? error.Message
            : $"Filter file '{path}' could not be read: {error.Message}";
        return new Finding(
            Id: "GEN004",
            Severity: Severity.Warning,
            Message: $"{reason} It is treated as missing.",
            Hint: "Writing the filter replaces the file. Keep a copy if the file should not be replaced.");
    }
}
