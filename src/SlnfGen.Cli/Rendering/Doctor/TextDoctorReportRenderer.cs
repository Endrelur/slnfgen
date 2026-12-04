using SlnfGen.Cli.Rendering.Text;
using SlnfGen.Cli.Timing;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;
using Spectre.Console;

namespace SlnfGen.Cli.Rendering.Doctor;

/// <summary>
/// Writes a doctor report for a person: one line per finding with OK, WARN or ERROR in front of it, and a summary. Quiet
/// output keeps the warnings and errors and the line that says whether there are errors.
/// </summary>
internal sealed class TextDoctorReportRenderer(IAnsiConsole console, IRunTimings timings) : IDoctorReportRenderer
{
    /// <summary>
    /// Gets the text format.
    /// </summary>
    public OutputFormat Format => OutputFormat.Text;

    /// <summary>
    /// Writes the report to the console.
    /// </summary>
    /// <param name="report">The report of the run.</param>
    /// <param name="options">What the report shows.</param>
    public void Render(DoctorReport report, RenderOptions options)
    {
        foreach (Finding finding in report.Findings)
        {
            if (options.Quiet && finding.Severity == Severity.Info)
            {
                continue;
            }

            WriteFinding(finding);
        }

        if (!options.Quiet || report.HasErrors)
        {
            WriteSummary(report);
        }

        ElapsedLine.WriteIfVerbose(console, timings, options.Verbose);
    }

    private void WriteFinding(Finding finding)
    {
        console.MarkupLine($"{LabelMarkup(finding.Severity)} {TextFormatting.Escape(finding.Id)} {TextFormatting.EscapeLine(finding.Message)}");
        if (finding.Hint is not null)
        {
            console.MarkupLine(FindingText.HintLine(finding.Hint));
        }
    }

    private void WriteSummary(DoctorReport report)
    {
        int okCount = report.Findings.Count(finding => finding.Severity == Severity.Info);
        int warningCount = report.Findings.Count(finding => finding.Severity == Severity.Warning);
        int errorCount = report.Findings.Count(finding => finding.Severity == Severity.Error);
        console.MarkupLine(FormattableString.Invariant(
            $"Summary: {okCount} ok, {warningCount} warning(s), {errorCount} error(s)."));
    }

    private static string LabelMarkup(Severity severity)
    {
        return severity switch
        {
            Severity.Error => "[red]ERROR[/]",
            Severity.Warning => "[yellow]WARN[/] ",
            _ => "[green]OK[/]   ",
        };
    }
}
