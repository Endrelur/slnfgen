using SlnfGen.Cli.Rendering.Json;
using SlnfGen.Contracts.Generate;
using System.Text.Json;

namespace SlnfGen.Benchmarks;

/// <summary>
/// The cold render phase of a run: turns the report into the JSON document that generate prints.
/// </summary>
internal static class ColdRenderPhase
{
    /// <summary>
    /// Renders a report as the JSON document that the command prints, and prints the phase timing.
    /// </summary>
    /// <param name="report">The report of a run.</param>
    /// <param name="clock">Prints the phase timing.</param>
    public static void Run(GenerationReport report, PhaseClock clock)
    {
        var document = GenerateJsonDocument.From(report);
        string json = JsonSerializer.Serialize(document, CliJsonContext.Default.GenerateJsonDocument);
        clock.Mark($"render json ({json.Length} chars)");
    }
}
