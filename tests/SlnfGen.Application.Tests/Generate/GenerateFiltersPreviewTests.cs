using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

public sealed class GenerateFiltersPreviewTests
{
    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Execute_DryRun_NeverCallsWriteAndReportsNoWrite()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: false);

        GenerationReport report = GenerateRuns.Execute(bench, TestConfig.Request(dryRun: true));

        GenerateRuns.WriteCount(bench).ShouldBe(0);
        report.Filters.Single().Written.ShouldBeNull();
    }

    [Fact]
    public void Execute_CheckOnlyWithMissingFile_NeverWritesAndReportsDrift()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: false);

        GenerationReport report = GenerateRuns.Execute(bench, TestConfig.Request(checkOnly: true));

        GenerateRuns.WriteCount(bench).ShouldBe(0);
        report.HasDrift.ShouldBeTrue();
        report.Filters.Single().Diff.Kind.ShouldBe(FilterChangeKind.New);
    }
}
