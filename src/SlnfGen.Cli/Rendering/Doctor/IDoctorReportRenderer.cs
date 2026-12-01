using SlnfGen.Contracts.Doctor;

namespace SlnfGen.Cli.Rendering.Doctor;

/// <summary>
/// Writes the report of a doctor run in one output format.
/// </summary>
internal interface IDoctorReportRenderer : IFormatRenderer
{
    /// <summary>
    /// Writes the report.
    /// </summary>
    /// <param name="report">The report of the run.</param>
    /// <param name="options">What the report shows.</param>
    void Render(DoctorReport report, RenderOptions options);
}
