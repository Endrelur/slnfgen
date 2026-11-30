using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

public sealed class GenerateFiltersExistingFileTests
{
    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Execute_ExistingFileUnreadable_ReportsWarningAndTreatsFileAsNew()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: false);
        GenerateScenario.StoreUnreadableDefaultFile(bench, "Access denied.");

        GenerationReport report = GenerateRuns.Execute(bench);

        report.Findings.ShouldBeFinding("GEN004", Severity.Warning, GenerateScenario.DefaultOutput, "Access denied.");
        report.Filters.Single().Diff.Kind.ShouldBe(FilterChangeKind.New);
    }

    [Fact]
    public void Execute_ExistingFileMissing_ReportsNoFindings()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: false);

        GenerateRuns.Execute(bench).Findings.ShouldBeEmpty();
    }
}
