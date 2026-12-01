using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

/// <summary>
/// Checks that cancelling generate between filters stops the run at the filter that was being written: the filter whose
/// write was running is the last one written, and the failure is the cancellation.
/// </summary>
public sealed class GenerateFiltersCancellationTests
{
    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Execute_CancelledInsideTheFirstWrite_ReturnsCancelledAndWritesExactlyOneFilter()
    {
        GenerateScenario.AddAppSolution(bench);
        TestConfig.Use(
            bench.ConfigLoader,
            FilterSpecBuilder.Named("Alpha").Include("App").Build(),
            FilterSpecBuilder.Named("Beta").Include("App").Build());
        using var cancellation = new CancellationTokenSource();
        List<string> requestedPaths = GenerateCancellation.CancelDuringFirstWrite(bench, cancellation);

        Result<GenerationReport> result = GenerateRuns.Attempt(bench, cancellationToken: cancellation.Token);

        result.ShouldBeCancelled();
        requestedPaths.Count.ShouldBe(1);
    }
}
