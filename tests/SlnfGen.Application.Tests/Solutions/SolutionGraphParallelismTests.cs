using Shouldly;
using SlnfGen.Application.Solutions;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Solutions;

public sealed class SolutionGraphParallelismTests
{
    private const string SolutionPath = "/repo/src/App.slnx";
    private const int ProjectCount = 20;

    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Load_ParallelReadingWithRandomDelays_MatchesSequentialGraphAndFindings()
    {
        bench.Solutions.Add(LargeSolution());
        bench.Solutions.MaxReadDelayMilliseconds = 5;

        string[] sequential = GraphQueries.Describe(LoadWith(parallelism: 1));
        string[] parallel = GraphQueries.Describe(LoadWith(parallelism: 4));

        parallel.ShouldBe(sequential);
    }

    private static SolutionFixture LargeSolution()
    {
        var fixture = new SolutionFixture(SolutionPath);
        for (int index = 0; index < ProjectCount; index++)
        {
            string projectPath = ProjectFile(index);
            fixture.WithProject(projectPath, ProjectFile(index + 1), ProjectFile(index + 3));
        }

        return fixture;
    }

    private static string ProjectFile(int index)
    {
        int wrapped = index % ProjectCount;
        return $"P{wrapped}/P{wrapped}.csproj";
    }

    private SolutionGraphSet LoadWith(int parallelism)
    {
        Result<SolutionGraphSet> result = SolutionGraphLoading.Load(
            bench,
            parallelism,
            CancellationToken.None,
            SolutionPath);
        return ResultAssertions.ValueOf(result);
    }
}
