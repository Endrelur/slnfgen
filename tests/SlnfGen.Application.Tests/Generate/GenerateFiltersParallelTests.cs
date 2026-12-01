using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Generate;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

public sealed class GenerateFiltersParallelTests
{
    [Fact]
    public void Execute_ParallelReadingWithRandomDelays_ProducesSameReportAndWritesAsSequential()
    {
        string[] sequential = RunLargeScenario(parallelism: 1);
        string[] parallel = RunLargeScenario(parallelism: 4);

        parallel.ShouldBe(sequential);
    }

    private static string[] RunLargeScenario(int parallelism)
    {
        var bench = new GenerateTestBench();
        bench.Solutions.Add(GenerateScenario.LargeSolution());
        bench.Solutions.MaxReadDelayMilliseconds = 5;
        TestConfig.Use(
            bench.ConfigLoader,
            FilterSpecBuilder.Named("First").Include("P0", withDependencies: true).Build(),
            FilterSpecBuilder.Named("Second").Include("P10", withDependencies: true).Build(),
            FilterSpecBuilder.Named("Third").Include("P3").Exclude("P4", withDependencies: true).Build());

        GenerationReport report = GenerateRuns.Execute(bench, TestConfig.Request(parallelism: parallelism));
        return ReportText.Describe(report).Concat(ReportText.DescribeWrites(bench)).ToArray();
    }
}
