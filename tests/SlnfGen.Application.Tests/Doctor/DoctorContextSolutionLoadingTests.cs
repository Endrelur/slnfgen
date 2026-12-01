using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class DoctorContextSolutionLoadingTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void LoadContext_SolutionLoads_KeepsModelAndGraphWithoutFindings()
    {
        bench.AddAppSolution();

        DoctorSolution solution = bench.LoadAppSolution();

        ResultAssertions.ValueOf(solution.Model).Projects.Count.ShouldBe(2);
        solution.Graph.ShouldNotBeNull();
        solution.Graph.Count.ShouldBe(2);
        solution.LoadFindings.ShouldBeEmpty();
    }

    [Fact]
    public void LoadContext_SolutionMissing_LeavesGraphNullAndAddsNoLoadFinding()
    {
        bench.Ports.Solutions.Fail(GenerateScenario.SolutionPath, new Error(ErrorCode.SolutionNotFound, "Missing."));

        DoctorSolution solution = bench.LoadAppSolution();

        ResultAssertions.ErrorOf(solution.Model).Code.ShouldBe(ErrorCode.SolutionNotFound);
        solution.Graph.ShouldBeNull();
        solution.LoadFindings.ShouldBeEmpty();
    }
}
