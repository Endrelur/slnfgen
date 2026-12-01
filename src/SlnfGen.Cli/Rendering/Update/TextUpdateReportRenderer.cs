using SlnfGen.Cli.Rendering.Text;
using SlnfGen.Contracts.Update;
using Spectre.Console;

namespace SlnfGen.Cli.Rendering.Update;

/// <summary>
/// Writes the one line that tells the person what the update found or did.
/// </summary>
internal sealed class TextUpdateReportRenderer(IAnsiConsole console) : IUpdateReportRenderer
{
    /// <summary>
    /// Gets the text format.
    /// </summary>
    public OutputFormat Format => OutputFormat.Text;

    /// <summary>
    /// Writes the outcome line. The line is shown in every verbosity, because it is the answer of the command.
    /// </summary>
    /// <param name="report">The report of the run.</param>
    /// <param name="options">Unused: the outcome line is the whole report.</param>
    public void Render(UpdateReport report, RenderOptions options)
    {
        string current = report.Current.ToString();
        string target = report.Target.ToString();
        string line = report.Outcome switch
        {
            UpdateOutcome.UpToDate => $"slnfgen {current} is up to date.",
            UpdateOutcome.UpdateAvailable => $"slnfgen {current} -> {target} available. Run 'slnfgen update' to install it.",
            UpdateOutcome.DowngradeAvailable =>
                $"slnfgen {current} -> {target} available. Run 'slnfgen update --version {target}' to install it.",
            UpdateOutcome.Updated => $"Updated slnfgen {current} -> {target} ({report.ReplacedPath}).",
            _ => $"Downgraded slnfgen {current} -> {target} ({report.ReplacedPath}).",
        };
        console.MarkupLine(TextFormatting.Escape(line));
    }
}
