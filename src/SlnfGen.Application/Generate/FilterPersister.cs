using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Compares a generated filter with the file on disk and writes it when the run is not a preview. It is the only place
/// where a filter file is read for comparison or written.
/// </summary>
internal sealed class FilterPersister(IFilterStore filterStore, IFilterDiffer filterDiffer)
{
    private readonly ExistingFilterReader existingReader = new(filterStore);

    /// <summary>
    /// Compares a generated filter with the file on disk, and writes it unless the run is a preview.
    /// </summary>
    /// <param name="filter">The filter the content was generated for.</param>
    /// <param name="outputPath">The path of the filter file.</param>
    /// <param name="generated">The generated filter content.</param>
    /// <param name="selectionFindings">The findings made during selection, which are carried into the run.</param>
    /// <param name="writeMode">Whether the file is written, or only compared with disk.</param>
    /// <returns>The run of the filter, or the failure of the write.</returns>
    public Result<FilterRun> Persist(
        FilterSpec filter,
        ProjectPath outputPath,
        SolutionFilter generated,
        IReadOnlyList<Finding> selectionFindings,
        WriteMode writeMode)
    {
        var findings = selectionFindings.ToList();
        SolutionFilter? existing = existingReader.Read(outputPath.Value, findings);
        FilterDiff diff = filterDiffer.Diff(existing: existing, generated: generated);

        if (writeMode == WriteMode.Preview)
        {
            return Result.Success(FilterRun.Create(filter, outputPath, generated, diff, written: null, findings));
        }

        return filterStore.Write(outputPath.Value, generated).Map(writeOutcome =>
            FilterRun.Create(filter, outputPath, generated, diff, writeOutcome, findings));
    }
}
