using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Generate;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

public sealed class GenerateFiltersOrderTests
{
    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Execute_TwoFilters_ReportsOutcomesInConfigurationOrder()
    {
        GenerateScenario.AddAppSolution(bench);
        TestConfig.Use(
            bench.ConfigLoader,
            FilterSpecBuilder.Named("Zeta").Include("App").Build(),
            FilterSpecBuilder.Named("Alpha").Include("Lib").Build());

        GenerationReport report = GenerateRuns.Execute(bench);

        report.Filters.Select(outcome => outcome.FilterName).ShouldBe(["Zeta", "Alpha"]);
    }

    [Fact]
    public void Execute_NoFilters_ReturnsEmptyReportWithoutDrift()
    {
        GenerateScenario.AddAppSolution(bench);
        TestConfig.Use(bench.ConfigLoader);

        GenerationReport report = GenerateRuns.Execute(bench);

        report.Filters.ShouldBeEmpty();
        report.Findings.ShouldBeEmpty();
        report.HasDrift.ShouldBeFalse();
    }
}
