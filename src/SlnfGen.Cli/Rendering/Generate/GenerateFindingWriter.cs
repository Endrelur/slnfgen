using SlnfGen.Cli.Rendering.Text;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using Spectre.Console;

namespace SlnfGen.Cli.Rendering.Generate;

/// <summary>
/// Writes the findings of a generate run, and the line that explains a failed check. Informational findings appear only in
/// verbose output.
/// </summary>
internal static class GenerateFindingWriter
{
    /// <summary>
    /// Writes each finding with its hint.
    /// </summary>
    /// <param name="console">The console to write to.</param>
    /// <param name="findings">The findings of the run.</param>
    /// <param name="verbose">True when informational findings should appear.</param>
    public static void WriteFindings(IAnsiConsole console, IReadOnlyList<Finding> findings, bool verbose)
    {
        foreach (Finding finding in findings)
        {
            if (finding.Severity == Severity.Info && !verbose)
            {
                continue;
            }

            console.MarkupLine(FindingText.Line(finding));
            if (verbose && finding.Details is not null)
            {
                foreach (string detail in finding.Details)
                {
                    console.MarkupLine(FindingText.DetailLine(detail));
                }
            }

            if (finding.Hint is not null)
            {
                console.MarkupLine(FindingText.HintLine(finding.Hint));
            }
        }
    }

    /// <summary>
    /// Writes the line that says how many filters differ from disk, so that a failed check explains itself.
    /// </summary>
    /// <param name="console">The console to write to.</param>
    /// <param name="filters">The outcome of each filter.</param>
    public static void WriteDriftLine(IAnsiConsole console, IReadOnlyList<FilterOutcome> filters)
    {
        int driftingCount = filters.Count(filter => filter.Diff.Kind != FilterChangeKind.Unchanged);
        string filterWord = driftingCount == 1 ? "filter differs" : "filters differ";
        console.MarkupLine(FormattableString.Invariant(
            $"[yellow]Drift:[/] {driftingCount} {filterWord} from disk or missing. Run generate without --check to update them."));
    }
}
