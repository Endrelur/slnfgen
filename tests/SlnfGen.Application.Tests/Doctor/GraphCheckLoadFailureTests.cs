using Shouldly;
using SlnfGen.Application.Doctor;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class GraphCheckLoadFailureTests
{
    [Fact]
    public void Run_GraphMissingWithLoadError_PassesLoadErrorThrough()
    {
        var loadError = new Finding("DOC030", Severity.Error, "The graph could not be built.");
        var solution = new DoctorSolution(
            SolutionPath: GenerateScenario.SolutionPath,
            Model: Result.Success(new SolutionModel(GenerateScenario.SolutionPath, "/repo/src", [], [])),
            Graph: null,
            LoadFindings: [loadError],
            Filters: []);

        IReadOnlyList<Finding> findings = new GraphCheck().Run(DoctorFixtures.ContextWith(solution));

        findings.ShouldBe([loadError]);
    }
}
