using NSubstitute;
using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor.Scenarios;

public sealed class DoctorGraphScenarioTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void Run_DuplicateProjectNames_ReportsWarningNamingBothProjects()
    {
        bench.Ports.Solutions.Add(new SolutionFixture(GenerateScenario.SolutionPath)
            .WithProject("App/Shared.csproj")
            .WithProject("Lib/Shared.csproj"));
        bench.UseConfig(FilterSpecBuilder.Named("All").Build());

        DoctorReport report = DoctorStandardChecks.Run(bench);

        report.Findings.ShouldBeFinding("DOC030", Severity.Warning, "App/Shared.csproj", "Lib/Shared.csproj");
        report.HasErrors.ShouldBeFalse();
    }

    [Fact]
    public void Run_ReferenceCycle_ReportsWarningNamingTheCycleMembers()
    {
        bench.Ports.Solutions.Add(new SolutionFixture(GenerateScenario.SolutionPath)
            .WithProject(GenerateScenario.AppPath, GenerateScenario.LibPath)
            .WithProject(GenerateScenario.LibPath, GenerateScenario.AppPath));
        bench.UseConfig(FilterSpecBuilder.Named("All").Build());

        DoctorReport report = DoctorStandardChecks.Run(bench);

        report.Findings.ShouldBeFinding("DOC030", Severity.Warning, GenerateScenario.AppPath, GenerateScenario.LibPath);
        report.HasErrors.ShouldBeFalse();
    }

    [Fact]
    public void Run_ListedProjectMissingOnDisk_ReportsErrorNamingIt()
    {
        bench.AddAppSolution();
        bench.UseConfig(DoctorTestBench.AppFilter());
        bench.Probes.FileSystem.FileExists(GenerateScenario.LibFullPath).Returns(returnThis: false);

        DoctorReport report = DoctorStandardChecks.Run(bench);

        report.Findings.ShouldBeFinding("DOC021", Severity.Error, GenerateScenario.LibPath);
        report.HasErrors.ShouldBeTrue();
    }
}
