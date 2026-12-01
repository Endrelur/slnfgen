using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

public sealed class GenerateFiltersFailureTests
{
    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Execute_ConfigCannotBeLoaded_ReturnsItsFailureAndReadsNothing()
    {
        var error = new Error(
            Code: ErrorCode.ConfigNotFound,
            Message: "No configuration.",
            Path: TestConfig.ConfigPath);
        TestConfig.Fail(bench.ConfigLoader, error);

        GenerateRuns.Attempt(bench).TryGetError(out Error failure).ShouldBeTrue();

        failure.ShouldBe(error);
        ReadCalls.ShouldNotHaveReadAnySolution(bench);
    }

    [Fact]
    public void Execute_SolutionCannotBeRead_ReturnsItsFailureAndWritesNothing()
    {
        var error = new Error(
            Code: ErrorCode.SolutionUnreadable,
            Message: "Corrupt solution.",
            Path: GenerateScenario.SolutionPath);
        GenerateScenario.UseAppFilter(bench, withDependencies: false);
        bench.Solutions.Fail(GenerateScenario.SolutionPath, error);

        ResultAssertions.ErrorOf(GenerateRuns.Attempt(bench)).ShouldBe(error);
        GenerateRuns.WriteCount(bench).ShouldBe(0);
    }
}
