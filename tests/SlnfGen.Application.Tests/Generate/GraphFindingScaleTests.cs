using Shouldly;
using SlnfGen.Application.Findings;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Generate;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

public sealed class GraphFindingScaleTests
{
    [Fact]
    public void Execute_TwentyThousandOutsideReferences_ReportBoundsEveryGraphFinding()
    {
        GenerationReport report = OutsideReferenceScenarios.Execute("/repo/src/App.slnx", count: 20000);

        report.Findings.Count.ShouldBeLessThanOrEqualTo(FindingCap.GraphLimit + 1);
        report.Findings.Count(finding => string.Equals(finding.Id, "GEN001", StringComparison.Ordinal))
            .ShouldBe(FindingCap.GraphLimit + 1);
        report.Findings[^1].Message.ShouldBe(
            "19000 more GEN001 findings for solution '/repo/src/App.slnx' were left out.");
    }
}
