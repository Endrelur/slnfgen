using SlnfGen.Contracts.Generate;

namespace SlnfGen.Cli.Rendering.Generate;

/// <summary>
/// Writes the report of a generate run in one output format.
/// </summary>
internal interface IGenerateReportRenderer : IFormatRenderer
{
    /// <summary>
    /// Writes the report.
    /// </summary>
    /// <param name="report">The report of the run.</param>
    /// <param name="options">What the report shows.</param>
    void Render(GenerationReport report, RenderOptions options);
}
