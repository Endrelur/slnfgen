using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Turns a generation report into plain lines, so that two reports can be compared as a whole with one assertion.
/// </summary>
internal static class ReportText
{
    /// <summary>
    /// Describes every filter outcome, finding and the drift flag of a report, in report order.
    /// </summary>
    /// <param name="report">The report to describe.</param>
    /// <returns>One line per outcome and finding, followed by the drift flag.</returns>
    public static string[] Describe(GenerationReport report)
    {
        List<string> lines = [];
        foreach (FilterOutcome outcome in report.Filters)
        {
            lines.Add(DescribeOutcome(outcome));
        }

        foreach (Finding finding in report.Findings)
        {
            lines.Add($"finding {finding.Id} {finding.Severity}: {finding.Message} | {finding.Hint}");
        }

        lines.Add($"hasDrift={report.HasDrift}");
        return lines.ToArray();
    }

    private static string DescribeOutcome(FilterOutcome outcome)
    {
        string added = string.Join(",", outcome.Diff.Added.Select(project => project.Value));
        string removed = string.Join(",", outcome.Diff.Removed.Select(project => project.Value));
        return $"filter {outcome.FilterName} path={outcome.OutputPath} projects={outcome.ProjectCount} "
            + $"kind={outcome.Diff.Kind} added=[{added}] removed=[{removed}] "
            + $"solutionChanged={outcome.Diff.SolutionPathChanged} written={outcome.Written}";
    }

    /// <summary>
    /// Describes every filter file a bench recorded, in write order.
    /// </summary>
    /// <param name="bench">The bench that recorded the writes.</param>
    /// <returns>One line per write with the path, the solution path and the projects.</returns>
    public static string[] DescribeWrites(GenerateTestBench bench)
    {
        return bench.Files.Writes
            .Select(write => DescribeWrite(write.Path, write.Filter))
            .ToArray();
    }

    private static string DescribeWrite(string path, SolutionFilter filter)
    {
        string projects = string.Join(",", GenerateScenario.ProjectPaths(filter));
        return $"{path} {filter.SolutionPath} {projects}";
    }
}
