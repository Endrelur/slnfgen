using Shouldly;
using SlnfGen.Application.Findings;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Findings;
using Xunit;

namespace SlnfGen.Application.Tests.Selection;

public sealed class SelectionFindingCapTests
{
    [Fact]
    public void Resolve_HundredExcludedReferences_KeepsTwentyFiveAndAddsOneSummary()
    {
        SelectionResult selection = SelectionScenarios.IncludedReferencingExcluded(count: 100);

        var excluded = selection.Findings
            .Where(finding => string.Equals(finding.Id, "SEL002", StringComparison.Ordinal))
            .ToList();
        excluded.Count.ShouldBe(FindingCap.SelectionLimit + 1);
        excluded[^1].Severity.ShouldBe(Severity.Warning);
        excluded[^1].Message.ShouldBe("75 more SEL002 findings for filter 'App' were left out.");
    }

    [Fact]
    public void Resolve_SameFilterTwice_ReturnsTheSameFindingsInTheSameOrder()
    {
        SelectionResult first = SelectionScenarios.IncludedReferencingExcluded(count: 100);
        SelectionResult second = SelectionScenarios.IncludedReferencingExcluded(count: 100);

        second.Findings.ShouldBe(first.Findings);
    }
}
