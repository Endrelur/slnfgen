using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Runs the doctor checks in their registered order and gathers their findings into one report.
/// </summary>
internal static class DoctorReportFactory
{
    /// <summary>
    /// Runs every check against the loaded context.
    /// </summary>
    /// <param name="checks">The checks, in the order they are run and reported.</param>
    /// <param name="context">What doctor loaded for the run.</param>
    /// <returns>The report with the findings of every check, in check order.</returns>
    public static DoctorReport Create(IEnumerable<IDoctorCheck> checks, DoctorContext context)
    {
        List<Finding> findings = [];
        foreach (IDoctorCheck check in checks)
        {
            findings.AddRange(check.Run(context));
        }

        return new DoctorReport(findings);
    }
}
