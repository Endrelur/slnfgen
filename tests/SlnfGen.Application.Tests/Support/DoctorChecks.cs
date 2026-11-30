using NSubstitute;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Creates doctor check substitutes that report fixed findings, so that tests of the use case control what each check
/// reports.
/// </summary>
internal static class DoctorChecks
{
    /// <summary>
    /// Creates a check that reports the given findings whatever the context holds.
    /// </summary>
    /// <param name="findings">The findings the check reports.</param>
    /// <returns>The check substitute.</returns>
    public static IDoctorCheck Reporting(params Finding[] findings)
    {
        IDoctorCheck check = Substitute.For<IDoctorCheck>();
        check.Run(Arg.Any<DoctorContext>()).Returns(findings);
        return check;
    }

    /// <summary>
    /// Asserts that a check was never run.
    /// </summary>
    /// <param name="check">The check substitute.</param>
    public static void ShouldNotHaveRun(IDoctorCheck check)
    {
        check.DidNotReceive().Run(Arg.Any<DoctorContext>());
    }
}
