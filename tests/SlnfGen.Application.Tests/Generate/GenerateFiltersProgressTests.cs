using NSubstitute;
using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

public sealed class GenerateFiltersProgressTests
{
    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Execute_Run_ReportsProjectReadingThenFilterWriting()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: true);

        GenerateRuns.Execute(bench);

        bench.Progress.Received(1).Start(phase: "Reading projects", total: 2);
        bench.Progress.Received(1).Start(phase: "Writing filters", total: 1);
        bench.Progress.Received(3).Advance();
        bench.Progress.Received(2).Complete();
    }

    [Fact]
    public void Execute_DryRun_StillReportsFilterWritingPhase()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: false);

        GenerateRuns.Execute(bench, TestConfig.Request(dryRun: true));

        bench.Progress.Received(1).Start(phase: "Writing filters", total: 1);
    }

    [Fact]
    public void Execute_CancelledBeforeRun_ReturnsCancelledAndWritesNothing()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: false);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        GenerateRuns.Attempt(bench, cancellationToken: cancellation.Token).ShouldBeCancelled();

        GenerateRuns.WriteCount(bench).ShouldBe(0);
    }

    [Fact]
    public void Execute_CancelledWhileReadingProjects_StopsWithoutWriting()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: true);
        using var cancellation = new CancellationTokenSource();
        bench.Progress.When(progress => progress.Advance()).Do(_ => cancellation.Cancel());

        GenerateRuns.Attempt(bench, cancellationToken: cancellation.Token).ShouldBeCancelled();

        GenerateRuns.WriteCount(bench).ShouldBe(0);
    }
}
