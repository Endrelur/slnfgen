using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

public sealed class GenerateFiltersDiffTests
{
    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Execute_ExistingFileWithDifferentProjects_ReportsAddedAndRemovedProjects()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: true);
        bench.Files.Store(GenerateScenario.DefaultOutput, GenerateScenario.Filter(
            "../src/App.slnx",
            GenerateScenario.AppPath,
            GenerateScenario.OldPath));

        GenerationReport report = GenerateRuns.Execute(bench, TestConfig.Request(showDiff: true));

        FilterDiff diff = report.Filters.Single().Diff;
        diff.Kind.ShouldBe(FilterChangeKind.Changed);
        diff.Added.Select(project => project.Value).ShouldBe([GenerateScenario.LibPath]);
        diff.Removed.Select(project => project.Value).ShouldBe([GenerateScenario.OldPath]);
        report.HasDrift.ShouldBeTrue();
    }

    [Fact]
    public void Execute_ExistingFileWithOtherSolutionPath_ReportsSolutionPathChanged()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: true);
        bench.Files.Store(GenerateScenario.DefaultOutput, GenerateScenario.Filter(
            "../old/App.slnx",
            GenerateScenario.AppPath,
            GenerateScenario.LibPath));

        FilterDiff diff = GenerateRuns.Execute(bench).Filters.Single().Diff;

        diff.SolutionPathChanged.ShouldBeTrue();
        diff.Kind.ShouldBe(FilterChangeKind.Changed);
    }
}
