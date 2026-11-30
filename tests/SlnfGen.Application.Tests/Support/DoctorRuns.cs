using SlnfGen.Application.Doctor;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Runs the doctor use case of a bench, so that tests state the checks they run and the report they expect.
/// </summary>
internal static class DoctorRuns
{
    /// <summary>
    /// Runs the use case with the given checks and asserts that it succeeded.
    /// </summary>
    /// <param name="bench">The bench that holds the substitutes.</param>
    /// <param name="checks">The checks to run, in order.</param>
    /// <returns>The report.</returns>
    public static DoctorReport Execute(DoctorTestBench bench, IEnumerable<IDoctorCheck> checks)
    {
        return ResultAssertions.ValueOf(Attempt(bench, checks, CancellationToken.None));
    }

    /// <summary>
    /// Lists the identifiers of a report's findings in report order.
    /// </summary>
    /// <param name="report">The report to read.</param>
    /// <returns>The identifiers.</returns>
    public static string[] FindingIds(DoctorReport report)
    {
        return report.Findings.Select(finding => finding.Id).ToArray();
    }

    /// <summary>
    /// Runs the use case with the given checks without asserting the outcome.
    /// </summary>
    /// <param name="bench">The bench that holds the substitutes.</param>
    /// <param name="checks">The checks to run, in order.</param>
    /// <param name="cancellationToken">The token the run observes.</param>
    /// <returns>The result of the run.</returns>
    public static Result<DoctorReport> Attempt(
        DoctorTestBench bench,
        IEnumerable<IDoctorCheck> checks,
        CancellationToken cancellationToken)
    {
        DoctorUseCase useCase = DoctorWiring.CreateUseCase(bench.Ports, checks);
        return useCase.Execute(new DoctorRequest(TestConfig.ConfigPath), cancellationToken);
    }
}
