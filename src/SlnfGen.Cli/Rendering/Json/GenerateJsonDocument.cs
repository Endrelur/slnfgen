using SlnfGen.Contracts.Generate;

namespace SlnfGen.Cli.Rendering.Json;

/// <summary>
/// The JSON document of a generate run.
/// </summary>
/// <param name="Filters">One entry per filter, in configuration order.</param>
/// <param name="Findings">The warnings and errors of the run.</param>
/// <param name="HasDrift">True when any filter differs from disk or is missing.</param>
internal sealed record GenerateJsonDocument(
    IReadOnlyList<FilterJson> Filters,
    IReadOnlyList<FindingJson> Findings,
    bool HasDrift)
{
    /// <summary>
    /// Converts a generate report to its JSON document.
    /// </summary>
    /// <param name="report">The report to convert.</param>
    /// <returns>The JSON document.</returns>
    public static GenerateJsonDocument From(GenerationReport report)
    {
        return new GenerateJsonDocument(
            Filters: report.Filters.Select(FilterJson.From).ToList(),
            Findings: report.Findings.Select(FindingJson.From).ToList(),
            HasDrift: report.HasDrift);
    }
}
