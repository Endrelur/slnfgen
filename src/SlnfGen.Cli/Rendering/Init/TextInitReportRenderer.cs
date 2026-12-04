using SlnfGen.Cli.Rendering.Text;
using SlnfGen.Contracts.Init;
using Spectre.Console;

namespace SlnfGen.Cli.Rendering.Init;

/// <summary>
/// Tells the person which configuration file init created and what to run next. Quiet output prints nothing on success.
/// </summary>
internal sealed class TextInitReportRenderer(IAnsiConsole console) : IInitReportRenderer
{
    /// <summary>
    /// Gets the text format.
    /// </summary>
    public OutputFormat Format => OutputFormat.Text;

    /// <summary>
    /// Writes the created paths and the next step.
    /// </summary>
    /// <param name="result">The files that init created.</param>
    /// <param name="options">What the output shows.</param>
    public void Render(InitResult result, RenderOptions options)
    {
        if (options.Quiet)
        {
            return;
        }

        console.MarkupLine($"[green]Created[/] {TextFormatting.EscapeLine(result.ConfigPath)}");
        console.MarkupLine($"Solution: {TextFormatting.EscapeLine(result.SolutionPath)}");
        console.MarkupLine("Next: run [bold]slnfgen generate[/] to write the filters.");
    }
}
