using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Generate;

/// <summary>
/// What generation produced for one filter, together with the findings made while producing it.
/// </summary>
/// <param name="Outcome">The outcome that the report shows for the filter.</param>
/// <param name="Findings">Warnings from selection and from reading the existing filter file.</param>
internal sealed record FilterRun(FilterOutcome Outcome, IReadOnlyList<Finding> Findings)
{
    /// <summary>
    /// Creates the run of one filter from what was generated and what was written.
    /// </summary>
    /// <param name="filter">The filter that was generated.</param>
    /// <param name="outputPath">The path of the filter file.</param>
    /// <param name="generated">The filter content that generation produced.</param>
    /// <param name="diff">How the content differs from the file on disk.</param>
    /// <param name="written">What the write did, or null when the run did not write.</param>
    /// <param name="findings">The findings made while producing the filter.</param>
    /// <returns>The run.</returns>
    public static FilterRun Create(
        FilterSpec filter,
        ProjectPath outputPath,
        SolutionFilter generated,
        FilterDiff diff,
        WriteOutcome? written,
        IReadOnlyList<Finding> findings)
    {
        var outcome = new FilterOutcome(
            FilterName: filter.Name,
            OutputPath: outputPath.Value,
            ProjectCount: generated.Projects.Count,
            Diff: diff,
            Written: written);
        return new FilterRun(Outcome: outcome, Findings: findings);
    }
}
