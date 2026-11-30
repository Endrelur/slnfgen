using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor.Scenarios;

public sealed class DoctorFilterScenarioTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void Run_IncludeMatchesNothing_ReportsErrorNamingFilterAndPattern()
    {
        bench.AddAppSolution();
        bench.UseConfig(FilterSpecBuilder.Named("App").Include("Missing").Build());

        DoctorReport report = DoctorStandardChecks.Run(bench);

        report.Findings.ShouldBeFinding("SEL001", Severity.Error, "'App'", "'Missing'");
        report.HasErrors.ShouldBeTrue();
    }

    [Fact]
    public void Run_ExclusionBreaksReference_ReportsWarningNamingBothProjects()
    {
        bench.AddAppSolution();
        bench.UseConfig(FilterSpecBuilder.Named("App").Include("App", withDependencies: true).Exclude("Lib").Build());

        DoctorReport report = DoctorStandardChecks.Run(bench);

        report.Findings.ShouldBeFinding("SEL002", Severity.Warning, GenerateScenario.AppPath, GenerateScenario.LibPath);
        report.HasErrors.ShouldBeFalse();
    }

    [Fact]
    public void Run_FileListsRemovedProject_ReportsWarningNamingIt()
    {
        bench.AddAppSolution();
        bench.UseConfig(DoctorTestBench.AppFilter());
        bench.Ports.Files.Store(
            GenerateScenario.DefaultOutput,
            GenerateScenario.Filter(
                TestConfig.DefaultSolutionPath,
                GenerateScenario.AppPath,
                GenerateScenario.OldPath));

        DoctorReport report = DoctorStandardChecks.Run(bench);

        report.Findings.ShouldBeFinding(
            "DOC043",
            Severity.Warning,
            GenerateScenario.DefaultOutput,
            GenerateScenario.OldPath);
        report.HasErrors.ShouldBeFalse();
    }
}
