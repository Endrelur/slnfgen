using SlnfGen.Cli.Rendering.Text;
using SlnfGen.Cli.Timing;
using SlnfGen.Contracts.Generate;
using Spectre.Console;

namespace SlnfGen.Cli.Rendering.Generate;

/// <summary>
/// Writes a generate report for a person: the filter table, the project changes when asked, the findings, and the
/// line that explains a check result. Quiet output keeps only what a person must act on.
/// </summary>
internal sealed class TextGenerateReportRenderer(IAnsiConsole console, IRunTimings timings) : IGenerateReportRenderer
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
    public void Render(GenerationReport report, RenderOptions options)
    {
        if (!options.Quiet)
        {
            console.Write(FilterTableBuilder.Build(report.Filters));
        }

        if (!options.Quiet && (options.ShowDiff || options.Verbose))
        {
            ProjectChangeWriter.Write(console, report.Filters);
        }

        GenerateFindingWriter.WriteFindings(console, report.Findings, options.Verbose);

        if (options.CheckOnly && report.HasDrift)
        {
            GenerateFindingWriter.WriteDriftLine(console, report.Filters);
        }

        ElapsedLine.WriteIfVerbose(console, timings, options.Verbose);
    }
}
