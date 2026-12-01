using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Findings;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

public sealed class GenerateFiltersSelectionFindingTests
{
    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Execute_IncludeMatchingNothing_CarriesSelectionWarningIntoReport()
    {
        GenerateScenario.AddAppSolution(bench);
        TestConfig.Use(bench.ConfigLoader, FilterSpecBuilder.Named("Backend").Include("Missing").Build());

        GenerationReport report = GenerateRuns.Execute(bench);

        report.Findings.ShouldBeFinding("SEL001", Severity.Warning, "Backend", "Missing");
        report.Filters.Single().ProjectCount.ShouldBe(0);
    }
}
