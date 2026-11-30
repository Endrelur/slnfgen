using SlnfGen.Cli.Host;
using SlnfGen.Cli.Rendering.Json;
using SlnfGen.Contracts.Init;
using System.Text.Json;

namespace SlnfGen.Cli.Rendering.Init;

/// <summary>
/// Writes the result of an init run as one JSON document on standard output.
/// </summary>
internal sealed class JsonInitReportRenderer(IRawOutput rawOutput) : IInitReportRenderer
{
    /// <summary>
    /// Gets the JSON format.
    /// </summary>
    public OutputFormat Format => OutputFormat.Json;

    /// <summary>
    /// Writes the created paths as a JSON document.
    /// </summary>
    /// <param name="result">The files that init created.</param>
    /// <param name="options">Unused: the JSON document always holds the full result.</param>
    public void Render(InitResult result, RenderOptions options)
    {
        var document = InitJsonDocument.From(result);
        rawOutput.WriteLine(JsonSerializer.Serialize(document, CliJsonContext.Default.InitJsonDocument));
    }
}
