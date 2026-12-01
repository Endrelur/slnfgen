using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class DoctorReportTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void Execute_TwoChecks_ReportsTheirFindingsInCheckOrder()
    {
        IDoctorCheck first = DoctorFixtures.Reporting(new Finding("A001", Severity.Info, "First."));
        IDoctorCheck second = DoctorFixtures.Reporting(
            new Finding("B001", Severity.Warning, "Second."),
            new Finding("B002", Severity.Info, "Third."));
        bench.UseConfig(DoctorTestBench.AppFilter());

        DoctorReport report = bench.Execute([first, second]);

        report.Findings.IdsOf().ShouldBe(["A001", "B001", "B002"]);
    }

    [Fact]
    public void Execute_CheckReportsError_ReportHasErrors()
    {
        IDoctorCheck check = DoctorFixtures.Reporting(new Finding("E001", Severity.Error, "Broken."));
        bench.UseConfig(DoctorTestBench.AppFilter());

        DoctorReport report = bench.Execute([check]);

        report.HasErrors.ShouldBeTrue();
    }

    [Fact]
    public void Execute_ChecksReportOnlyWarnings_ReportHasNoErrors()
    {
        IDoctorCheck check = DoctorFixtures.Reporting(new Finding("W001", Severity.Warning, "Odd."));
        bench.UseConfig(DoctorTestBench.AppFilter());

        DoctorReport report = bench.Execute([check]);

        report.HasErrors.ShouldBeFalse();
    }
}
