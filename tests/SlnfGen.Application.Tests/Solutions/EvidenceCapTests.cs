using Shouldly;
using SlnfGen.Application.Solutions;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Application.Tests.Solutions;

/// <summary>
/// Checks the caps and the counts of the evidence that a summary finding carries (accuracy-gaps T4, scenarios 44 and 45): at most 50
/// sites, 20 projects, 50 edges and 200 elements, with the exact counts and the truncated flag.
/// </summary>
public sealed class EvidenceCapTests
{
    private static readonly ProjectPath Source = ProjectPath.From("src/A/A.csproj");

    [Fact]
    public void UndefinedProperty_WithFiftyOneSites_ListsFiftyAndSaysTruncated()
    {
        var aggregator = new ImportFindingAggregator(collectEvidence: true);
        aggregator.Add(new UnresolvedReference("Flag", "first used in 'src/A/A.csproj' (line 1)", UnresolvedReferenceKind.UndefinedPropertyEmpty, 1), Source);
        for (int line = 1; line <= 51; line++)
        {
            aggregator.AddFact(Source, Fact(UnresolvedReferenceKind.UndefinedPropertyEmpty, "src/A/A.csproj", line, "Flag"));
        }

        Finding gen007 = Summaries(aggregator).Single(finding => string.Equals(finding.Id, "GEN007", StringComparison.Ordinal));

        FindingEvidence element = gen007.Evidence!.Single();
        element.Sites.Count.ShouldBe(50);
        element.SiteCount.ShouldBe(51);
        element.Truncated.ShouldBeTrue();
        element.Sites[0].ShouldBe(new EvidenceSite("src/A/A.csproj", 1));
    }

    [Theory]
    [InlineData(50, false)]
    [InlineData(51, true)]
    [InlineData(20_000, true)]
    public void Properties_AreCappedAtFiftyAndSaysTruncated(int count, bool truncated)
    {
        // Security review F7: a condition that reads 20,000 properties gave 20,000 names in each element. The list is cut like the
        // sites, sorted, with the truncated flag; no count field is added, so the shape of the evidence does not change.
        string[] names = [.. Enumerable.Range(0, count).Select(index => $"P{index:D5}")];

        FindingEvidence element = SlnfGen.Application.Findings.EvidenceBuilder.Build(
            kind: EvidenceKind.UndecidedCondition,
            file: "src/A/A.csproj",
            line: 1,
            properties: names.Reverse(),
            function: null,
            dimension: null,
            sites: [],
            projects: [],
            edges: []);

        element.Properties.Count.ShouldBe(Math.Min(count, SlnfGen.Application.Findings.EvidenceBuilder.MaxProperties));
        element.Properties[0].ShouldBe("P00000");
        element.Truncated.ShouldBe(truncated);
    }

    [Fact]
    public void Projects_AreCappedAtTwentyWithTheExactCount()
    {
        var aggregator = new ImportFindingAggregator(collectEvidence: true);
        for (int index = 0; index < 25; index++)
        {
            var project = ProjectPath.From($"src/P{index:D2}/P{index:D2}.csproj");
            aggregator.Add(Undecided("src/Shared.props", 4, "reason"), project);
        }

        FindingEvidence element = Summaries(aggregator).Single(finding => string.Equals(finding.Id, "GEN006", StringComparison.Ordinal)).Evidence!.Single();

        element.Projects.Count.ShouldBe(20);
        element.ProjectCount.ShouldBe(25);
        element.Truncated.ShouldBeTrue();
    }

    [Fact]
    public void Edges_AreCappedAtFiftyWithTheExactCount()
    {
        var aggregator = new ImportFindingAggregator(collectEvidence: true);
        aggregator.Add(Undecided("src/A/A.csproj", 7, "reason"), Source);
        for (int index = 0; index < 60; index++)
        {
            aggregator.AddFact(Source, Fact(UnresolvedReferenceKind.UnknownCondition, "src/A/A.csproj", 7, target: $"src/T{index:D2}/T.csproj"));
        }

        FindingEvidence element = Summaries(aggregator).Single(finding => string.Equals(finding.Id, "GEN006", StringComparison.Ordinal)).Evidence!.Single();

        element.Edges.Count.ShouldBe(50);
        element.EdgeCount.ShouldBe(60);
        element.Truncated.ShouldBeTrue();
    }

    [Fact]
    public void Elements_AreCappedAtTwoHundredAndSorted()
    {
        var aggregator = new ImportFindingAggregator(collectEvidence: true);
        for (int line = 300; line >= 1; line--)
        {
            aggregator.Add(Undecided("src/A/A.csproj", line, "reason"), Source);
        }

        Finding finding = Summaries(aggregator).Single(item => string.Equals(item.Id, "GEN006", StringComparison.Ordinal));
        IReadOnlyList<FindingEvidence> elements = finding.Evidence!;

        elements.Count.ShouldBe(200);
        elements.Select(element => element.Line).ShouldBe(Enumerable.Range(1, 200));
        // The element cap is a count of what was left out, not a flag on the last element: that element's lists were not cut.
        finding.EvidenceOmitted.ShouldBe(100);
        elements[^1].Truncated.ShouldBeFalse();
    }

    private static List<Finding> Summaries(ImportFindingAggregator aggregator)
    {
        var findings = new List<Finding>();
        aggregator.AddFindings(findings);
        return findings;
    }

    private static UnresolvedReference Undecided(string file, int line, string reason)
    {
        return new UnresolvedReference(file, reason, UnresolvedReferenceKind.UnknownCondition, line);
    }

    private static ReferenceFact Fact(UnresolvedReferenceKind construct, string file, int line, string? name = null, string? target = null)
    {
        return new ReferenceFact(
            Construct: construct,
            File: file,
            Line: line,
            Names: name is null ? [] : [name],
            Target: target);
    }
}
