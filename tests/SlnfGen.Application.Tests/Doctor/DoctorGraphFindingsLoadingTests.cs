using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class DoctorGraphFindingsLoadingTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void LoadContext_ProjectCannotBeRead_KeepsGraphAndReportsProjectFinding()
    {
        bench.Ports.Solutions.Add(new SolutionFixture(GenerateScenario.SolutionPath)
            .WithProject(GenerateScenario.AppPath, GenerateScenario.LibPath)
            .WithUnreadableProject(GenerateScenario.LibPath, "Broken XML."));

        DoctorSolution solution = bench.LoadAppSolution();

        solution.Graph.ShouldNotBeNull();
        solution.LoadFindings.ShouldBeFinding("GEN003", Severity.Error, GenerateScenario.LibPath, "Broken XML.");
    }
}
