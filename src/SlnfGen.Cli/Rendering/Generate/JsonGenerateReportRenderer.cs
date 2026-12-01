using SlnfGen.Cli.Host;
using SlnfGen.Cli.Rendering.Json;
using SlnfGen.Contracts.Generate;
using System.Text.Json;

namespace SlnfGen.Cli.Rendering.Generate;

/// <summary>
/// Writes a generate report as one JSON document on standard output, with no console markup.
/// </summary>
internal sealed class JsonGenerateReportRenderer(IRawOutput rawOutput) : IGenerateReportRenderer
{
    /// <summary>
    /// Gets the JSON format.
    /// </summary>
    public OutputFormat Format => OutputFormat.Json;

    /// <summary>
    /// Writes the report as a JSON document. Verbosity and quiet do not change JSON output.
    /// </summary>
    /// <param name="report">The report of the run.</param>
    /// <param name="options">Unused: the JSON document always holds the full report.</param>
    public void Render(GenerationReport report, RenderOptions options)
    {
        var document = GenerateJsonDocument.From(report);
        rawOutput.WriteLine(JsonSerializer.Serialize(document, CliJsonContext.Default.GenerateJsonDocument));
    }
}
