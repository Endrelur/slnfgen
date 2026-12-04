using Shouldly;
using SlnfGen.Application.Findings;
using SlnfGen.Domain.Findings;
using Xunit;

namespace SlnfGen.Application.Tests.Findings;

public sealed class FindingCapTests
{
    private const string Hint = "Narrow the rules to see the rest.";

    [Fact]
    public void Limit_FewerFindingsThanTheLimit_ReturnsThemUnchanged()
    {
        Finding[] findings = Numbered("SEL002", Severity.Warning, count: 3);

        IReadOnlyList<Finding> capped = FindingCap.Limit(findings, limit: 25, scope: "filter 'App'", summaryHint: Hint);

        capped.ShouldBe(findings);
    }

    [Fact]
    public void Limit_MoreFindingsThanTheLimit_KeepsTheFirstAndAddsOneSummaryWithTheCount()
    {
        Finding[] findings = Numbered("SEL002", Severity.Warning, count: 30);

        IReadOnlyList<Finding> capped = FindingCap.Limit(findings, limit: 25, scope: "filter 'App'", summaryHint: Hint);

        capped.Count.ShouldBe(26);
        capped.Take(25).ShouldBe(findings.Take(25).ToList());
        Finding summary = capped[25];
        summary.Id.ShouldBe("SEL002");
        summary.Severity.ShouldBe(Severity.Warning);
        summary.Message.ShouldBe("5 more SEL002 findings for filter 'App' were left out.");
        summary.Hint.ShouldBe(Hint);
    }

    [Fact]
    public void Limit_IdAndSeverityAreCappedSeparately_SummariesFollowFirstSeenOrder()
    {
        Finding[] findings =
        [
            .. Numbered("GEN002", Severity.Warning, count: 3),
            .. Numbered("GEN002", Severity.Info, count: 3),
            .. Numbered("GEN001", Severity.Warning, count: 1),
            .. Numbered("GEN002", Severity.Warning, count: 1, startAt: 3),
        ];

        IReadOnlyList<Finding> capped = FindingCap.Limit(findings, limit: 2, scope: "solution 'App'", summaryHint: Hint);

        capped.Select(Describe).ShouldBe(
        [
            "GEN002 Warning GEN002-0",
            "GEN002 Warning GEN002-1",
            "GEN002 Info GEN002-0",
            "GEN002 Info GEN002-1",
            "GEN001 Warning GEN001-0",
            "GEN002 Warning 2 more GEN002 findings for solution 'App' were left out.",
            "GEN002 Info 1 more GEN002 findings for solution 'App' were left out.",
        ]);
    }

    [Fact]
    public void Limit_SummariesOfTwoIds_FollowTheOrderOfTheirFirstFinding_NotTheirIds()
    {
        // GEN002 is seen first, so its summary comes first, although GEN001 sorts before it.
        Finding[] findings =
        [
            .. Numbered("GEN002", Severity.Warning, count: 3),
            .. Numbered("GEN001", Severity.Warning, count: 3),
        ];

        IReadOnlyList<Finding> capped = FindingCap.Limit(findings, limit: 1, scope: "solution 'App'", summaryHint: Hint);

        capped.Select(Describe).ShouldBe(
        [
            "GEN002 Warning GEN002-0",
            "GEN001 Warning GEN001-0",
            "GEN002 Warning 2 more GEN002 findings for solution 'App' were left out.",
            "GEN001 Warning 2 more GEN001 findings for solution 'App' were left out.",
        ]);
    }

    [Fact]
    public void Limit_SameInputTwice_ReturnsTheSameFindingsInTheSameOrder()
    {
        Finding[] findings = Numbered("SEL001", Severity.Error, count: 40);

        IReadOnlyList<Finding> first = FindingCap.Limit(findings, limit: 25, scope: "filter 'App'", summaryHint: Hint);
        IReadOnlyList<Finding> second = FindingCap.Limit(findings, limit: 25, scope: "filter 'App'", summaryHint: Hint);

        second.ShouldBe(first);
    }

    private static Finding[] Numbered(string id, Severity severity, int count, int startAt = 0)
    {
        return Enumerable.Range(startAt, count)
            .Select(index => new Finding(Id: id, Severity: severity, Message: $"{id}-{index}"))
            .ToArray();
    }

    private static string Describe(Finding finding)
    {
        return $"{finding.Id} {finding.Severity} {finding.Message}";
    }
}
