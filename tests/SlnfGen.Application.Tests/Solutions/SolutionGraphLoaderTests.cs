using NSubstitute;
using Shouldly;
using SlnfGen.Application.Solutions;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Solutions;

public sealed class SolutionGraphLoaderTests
{
    private const string SolutionPath = "/repo/src/App.slnx";
    private const string OtherSolutionPath = "/repo/tools/Tools.slnx";
    private const string AppPath = "App/App.csproj";
    private const string LibPath = "Lib/Lib.csproj";

    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Load_TwoFiltersOnSameSolution_ReadsSolutionOnce()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithProject(AppPath));

        SolutionGraphLoading.Load(bench, 1, CancellationToken.None, SolutionPath, SolutionPath);

        bench.SolutionReader.Received(1).Read(SolutionPath);
    }

    [Fact]
    public void Load_ProjectReferencesInsideSolution_BecomeGraphEdges()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithProject(AppPath, LibPath).WithProject(LibPath));

        ProjectGraph graph = GraphQueries.GraphOf(Load(SolutionPath), SolutionPath);

        graph.DependenciesOf(GraphQueries.IdOf(graph, AppPath)).ToArray()
            .ShouldBe([GraphQueries.IdOf(graph, LibPath)]);
    }

    [Fact]
    public void Load_TwoSolutionsWithSameProjectPath_BuildsOneGraphPerSolution()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithProject(AppPath, LibPath).WithProject(LibPath));
        bench.Solutions.Add(new SolutionFixture(OtherSolutionPath).WithProject(AppPath).WithProject(LibPath));

        SolutionGraphSet graphs = Load(SolutionPath, OtherSolutionPath);

        ProjectGraph firstGraph = GraphQueries.GraphOf(graphs, SolutionPath);
        ProjectGraph secondGraph = GraphQueries.GraphOf(graphs, OtherSolutionPath);
        firstGraph.DependenciesOf(GraphQueries.IdOf(firstGraph, AppPath)).ToArray()
            .ShouldBe([GraphQueries.IdOf(firstGraph, LibPath)]);
        secondGraph.DependenciesOf(GraphQueries.IdOf(secondGraph, AppPath)).ToArray().ShouldBeEmpty();
    }

    [Fact]
    public void Load_SolutionCannotBeRead_ReturnsItsFailure()
    {
        var error = new Error(Code: ErrorCode.SolutionUnreadable, Message: "Broken solution.", Path: SolutionPath);
        bench.Solutions.Fail(SolutionPath, error);

        Result<SolutionGraphSet> result = SolutionGraphLoading.Load(bench, 1, CancellationToken.None, SolutionPath);

        ResultAssertions.ErrorOf(result).ShouldBe(error);
    }

    private SolutionGraphSet Load(params string[] solutionPaths)
    {
        return ResultAssertions.ValueOf(SolutionGraphLoading.Load(bench, 1, CancellationToken.None, solutionPaths));
    }
}
