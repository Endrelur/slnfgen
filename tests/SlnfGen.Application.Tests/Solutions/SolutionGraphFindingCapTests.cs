using Shouldly;
using SlnfGen.Application.Findings;
using SlnfGen.Application.Solutions;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Solutions;

public sealed class SolutionGraphFindingCapTests
{
    private const string SolutionPath = "/repo/src/App.slnx";

    [Fact]
    public void Load_ThreeThousandOutsideReferences_KeepsOneThousandAndAddsOneSummary()
    {
        string[] findings = LoadAndDescribe(count: 3000, parallelism: 1, maxReadDelayMilliseconds: 0);

        findings.Length.ShouldBe(FindingCap.GraphLimit + 1);
        findings[^1].ShouldBe(
            "GEN001|Warning|2000 more GEN001 findings for solution '/repo/src/App.slnx' were left out.");
    }

    [Fact]
    public void Load_ThreeThousandOutsideReferences_ParallelReportsSameFindingsInSameOrder()
    {
        string[] sequential = LoadAndDescribe(count: 3000, parallelism: 1, maxReadDelayMilliseconds: 1);
        string[] parallel = LoadAndDescribe(count: 3000, parallelism: 4, maxReadDelayMilliseconds: 1);

        parallel.ShouldBe(sequential);
    }

    private static string[] LoadAndDescribe(int count, int parallelism, int maxReadDelayMilliseconds)
    {
        var bench = new GenerateTestBench();
        bench.Solutions.Add(OutsideReferenceScenarios.Build(SolutionPath, count));
        bench.Solutions.MaxReadDelayMilliseconds = maxReadDelayMilliseconds;
        Result<SolutionGraphSet> loaded = SolutionGraphLoading.Load(bench, parallelism, CancellationToken.None, SolutionPath);
        return ResultAssertions.ValueOf(loaded).Findings
            .Select(finding => $"{finding.Id}|{finding.Severity}|{finding.Message}")
            .ToArray();
    }
}
