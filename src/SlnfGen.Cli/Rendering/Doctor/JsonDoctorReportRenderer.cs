using SlnfGen.Cli.Host;
using SlnfGen.Cli.Rendering.Json;
using SlnfGen.Contracts.Doctor;
using System.Text.Json;

namespace SlnfGen.Cli.Rendering.Doctor;

/// <summary>
/// Writes a doctor report as one JSON document on standard output, with no console markup.
/// </summary>
internal sealed class JsonDoctorReportRenderer(IRawOutput rawOutput) : IDoctorReportRenderer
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
    public void Render(DoctorReport report, RenderOptions options)
    {
        var document = DoctorJsonDocument.From(report);
        rawOutput.WriteLine(JsonSerializer.Serialize(document, CliJsonContext.Default.DoctorJsonDocument));
    }
}
