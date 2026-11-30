using SlnfGen.Cli.Host;
using SlnfGen.Cli.Rendering.Json;
using SlnfGen.Domain.Results;
using System.Text.Json;

namespace SlnfGen.Cli.Rendering.Failure;

/// <summary>
/// Writes an error as one JSON document on standard output, so that a script can read the code without parsing text.
/// </summary>
internal sealed class JsonFailureRenderer(IRawOutput rawOutput) : IFailureRenderer
{
    /// <summary>
    /// Gets the JSON format.
    /// </summary>
    public OutputFormat Format => OutputFormat.Json;

    /// <summary>
    /// Writes the error as a JSON document.
    /// </summary>
    /// <param name="error">The error that stopped the command.</param>
    public void Render(Error error)
    {
        var document = ErrorDocument.From(error);
        rawOutput.WriteLine(JsonSerializer.Serialize(document, CliJsonContext.Default.ErrorDocument));
    }
}
