using NSubstitute;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Projects;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

public sealed class SolutionGraphProgressTests
{
    private const string SolutionPath = "/repo/src/App.slnx";

    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Load_Progress_StartsWithProjectCountAdvancesPerProjectAndCompletes()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath)
            .WithProject("App/App.csproj")
            .WithProject("Lib/Lib.csproj")
            .WithProject("Broken/Broken.csproj"));

        SolutionGraphLoading.Load(bench, 1, CancellationToken.None, SolutionPath);

        bench.Progress.Received(1).Start(phase: "Reading projects", total: 3);
        bench.Progress.Received(3).Advance();
        bench.Progress.Received(1).Complete();
    }

    [Fact]
    public void Load_CancelledBeforeReading_ReturnsCancelledFailure()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithProject("App/App.csproj"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        SolutionGraphLoading.Load(bench, 1, cancellation.Token, SolutionPath).ShouldBeCancelled();
        bench.ProjectReader.DidNotReceive().Read(Arg.Any<ProjectReadRequest>());
    }
}
