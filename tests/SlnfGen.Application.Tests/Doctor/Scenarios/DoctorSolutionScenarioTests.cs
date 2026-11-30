using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Results;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor.Scenarios;

public sealed class DoctorSolutionScenarioTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void Run_SolutionMissing_ReportsOneErrorAndSkipsDependentChecks()
    {
        bench.Ports.Solutions.Fail(GenerateScenario.SolutionPath, new Error(ErrorCode.SolutionNotFound, "Missing."));
        bench.UseConfig(DoctorTestBench.AppFilter());

        DoctorReport report = DoctorStandardChecks.Run(bench);

        report.Findings.ErrorIdsOf().ShouldBe(["DOC020"]);
        report.Findings.ShouldHaveNoFindingWithId("DOC021", "DOC030", "DOC040", "DOC041", "DOC043", "SEL001", "SEL002");
    }

    [Fact]
    public void Run_ConfigMissing_ReportsOneConfigErrorAndOnlyEnvironmentOtherwise()
    {
        bench.FailConfig(ErrorCode.ConfigNotFound, "No configuration file.");

        DoctorReport report = DoctorStandardChecks.Run(bench);

        string[] nonEnvironmentIds = report.Findings.IdsOf()
            .Where(id => !string.Equals(id, "DOC001", StringComparison.Ordinal))
            .ToArray();
        nonEnvironmentIds.ShouldBe(["DOC010"]);
        report.HasErrors.ShouldBeTrue();
    }
}
