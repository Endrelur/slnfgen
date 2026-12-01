using SlnfGen.Contracts.Update;

namespace SlnfGen.Cli.Rendering.Update;

/// <summary>
/// Writes the report of an update run in one output format.
/// </summary>
internal interface IUpdateReportRenderer : IFormatRenderer
{
    /// <summary>
    /// Writes the report.
    /// </summary>
    /// <param name="report">The report of the run.</param>
    /// <param name="options">What the report shows.</param>
    void Render(UpdateReport report, RenderOptions options);
}
