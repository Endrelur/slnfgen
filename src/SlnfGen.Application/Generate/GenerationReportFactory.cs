using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Assembles the report of a generate run from the outcome of each filter, so that the drift rule lives in one place.
/// </summary>
internal static class GenerationReportFactory
{
    /// <summary>
    /// Creates the report of a run.
    /// </summary>
    /// <param name="runs">What each filter produced, in configuration order.</param>
    /// <param name="loadFindings">Findings from loading the solutions, which come before the filter findings.</param>
    /// <returns>The report. It shows drift when any filter differs from the file on disk or has none.</returns>
    public static GenerationReport Create(IReadOnlyList<FilterRun> runs, IReadOnlyList<Finding> loadFindings)
    {
        var outcomes = runs.Select(run => run.Outcome).ToList();
        List<Finding> findings = [.. loadFindings, .. runs.SelectMany(run => run.Findings)];
        bool hasDrift = outcomes.Any(outcome => outcome.Diff.Kind != FilterChangeKind.Unchanged);
        return new GenerationReport(Filters: outcomes, Findings: findings, HasDrift: hasDrift);
    }
}
