using SlnfGen.Domain.Findings;

namespace SlnfGen.Contracts.Doctor;

/// <summary>
/// The complete result of a doctor run, which the command renders as text or JSON.
/// </summary>
/// <param name="Findings">The results of every check, in check order. Each passing area contributes one
/// informational finding.</param>
public sealed record DoctorReport(IReadOnlyList<Finding> Findings)
{
    /// <summary>
    /// Gets a value that is true when any check found an error, which makes the command exit with a failure code.
    /// </summary>
    public bool HasErrors => Findings.Any(finding => finding.Severity == Severity.Error);
}
