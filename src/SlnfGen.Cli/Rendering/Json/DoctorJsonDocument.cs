using SlnfGen.Contracts.Doctor;

namespace SlnfGen.Cli.Rendering.Json;

/// <summary>
/// The JSON document of a doctor run.
/// </summary>
/// <param name="Findings">The result of every check, in check order.</param>
/// <param name="HasErrors">True when any check found an error.</param>
internal sealed record DoctorJsonDocument(IReadOnlyList<FindingJson> Findings, bool HasErrors)
{
    /// <summary>
    /// Converts a doctor report to its JSON document.
    /// </summary>
    /// <param name="report">The report to convert.</param>
    /// <returns>The JSON document.</returns>
    public static DoctorJsonDocument From(DoctorReport report)
    {
        return new DoctorJsonDocument(
            Findings: report.Findings.Select(FindingJson.From).ToList(),
            HasErrors: report.HasErrors);
    }
}
