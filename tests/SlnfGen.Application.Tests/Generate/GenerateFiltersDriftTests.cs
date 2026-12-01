using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

public sealed class GenerateFiltersDriftTests
{
    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Execute_CheckOnlyWithFileThatMatches_ReportsNoDrift()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: true);
        bench.Files.Store(GenerateScenario.DefaultOutput, GenerateScenario.AppAndLibFilter());

        GenerationReport report = GenerateRuns.Execute(bench, TestConfig.Request(checkOnly: true));

        report.HasDrift.ShouldBeFalse();
        report.Filters.Single().Diff.Kind.ShouldBe(FilterChangeKind.Unchanged);
    }

    [Fact]
    public void Execute_NewFile_ReportsNewAndWrites()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: false);

        FilterOutcome outcome = GenerateRuns.Execute(bench).Filters.Single();

        outcome.Diff.Kind.ShouldBe(FilterChangeKind.New);
        outcome.Written.ShouldBe(WriteOutcome.Written);
        outcome.OutputPath.ShouldBe(GenerateScenario.DefaultOutput);
    }

    [Fact]
    public void Execute_ExistingFileAlreadyUpToDate_ReportsWriteOutcomeUnchanged()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: true);
        bench.Files.Store(GenerateScenario.DefaultOutput, GenerateScenario.AppAndLibFilter());
        bench.Files.ReportWriteOutcome(GenerateScenario.DefaultOutput, WriteOutcome.Unchanged);

        GenerationReport report = GenerateRuns.Execute(bench);

        report.Filters.Single().Written.ShouldBe(WriteOutcome.Unchanged);
        report.HasDrift.ShouldBeFalse();
    }
}
