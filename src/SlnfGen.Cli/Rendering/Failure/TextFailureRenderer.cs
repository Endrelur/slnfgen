using SlnfGen.Cli.Rendering.Text;
using SlnfGen.Domain.Results;
using Spectre.Console;

namespace SlnfGen.Cli.Rendering.Failure;

/// <summary>
/// Shows an error as a message and, when the error names a file, the path of that file.
/// </summary>
internal sealed class TextFailureRenderer(IAnsiConsole console) : IFailureRenderer
{
    /// <summary>
    /// Gets the text format.
    /// </summary>
    public OutputFormat Format => OutputFormat.Text;

    /// <summary>
    /// Writes the error message, and the path when there is one.
    /// </summary>
    /// <param name="error">The error that stopped the command.</param>
    public void Render(Error error)
    {
        console.MarkupLine($"[red]Error:[/] {TextFormatting.EscapeLine(error.Message)}");
        if (error.Path is not null)
        {
            console.MarkupLine($"[dim]Path:[/] {TextFormatting.EscapeLine(error.Path)}");
        }
    }
}
