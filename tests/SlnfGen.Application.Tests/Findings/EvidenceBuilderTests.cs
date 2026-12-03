using Shouldly;
using SlnfGen.Application.Findings;
using SlnfGen.Domain.Findings;
using Xunit;

namespace SlnfGen.Application.Tests.Findings;

/// <summary>
/// Checks the caps of an element's lists at their exact boundaries, and the order that the JSON output depends on: the sites,
/// the edges, the property names and the elements of a finding.
/// </summary>
public sealed class EvidenceBuilderTests
{
    private const string Source = "src/A/A.csproj";

    [Fact]
    public void Build_ExactlyFiftySites_IsNotTruncated()
    {
        // The site cap is 50 (accuracy-gaps scenario 44): fifty sites are all kept, and nothing was cut.
        FindingEvidence element = Build(sites: Sites(50));

        element.Sites.Count.ShouldBe(50);
        element.Truncated.ShouldBeFalse();
    }

    [Fact]
    public void Build_FiftyOneSites_KeepsTheFirstFiftyInOrder()
    {
        // One site over the cap: fifty are kept, the first in file and line order, and the element says it was truncated.
        FindingEvidence element = Build(sites: Sites(51));

        element.Sites.Count.ShouldBe(50);
        element.Sites[0].ShouldBe(new EvidenceSite(Source, 1));
        element.Sites[^1].ShouldBe(new EvidenceSite(Source, 50));
        element.Truncated.ShouldBeTrue();
    }

    [Fact]
    public void Build_EdgesFromOneProject_AreOrderedByTheirTarget()
    {
        // Edges sort by source and then by target, ordinally: the target B comes before Z, whatever order they were given in.
        var edges = new List<EvidenceEdge>
        {
            new(From: Source, To: "src/Z/Z.csproj"),
            new(From: Source, To: "src/B/B.csproj"),
        };

        FindingEvidence element = Build(edges: edges);

        element.Edges.ShouldBe([new EvidenceEdge(Source, "src/B/B.csproj"), new EvidenceEdge(Source, "src/Z/Z.csproj")]);
    }

    [Fact]
    public void Build_PropertyNames_AreDistinctAndOrdinal()
    {
        FindingEvidence element = Build(properties: ["Zeta", "Alpha", "Zeta"]);

        element.Properties.ShouldBe(["Alpha", "Zeta"]);
    }

    [Fact]
    public void Finish_ExactlyTwoHundredElements_IsNotTruncated()
    {
        // The element cap is 200: two hundred elements are all kept, and the last one is not marked as cut.
        var elements = new List<FindingEvidence>();
        for (int line = 1; line <= 200; line++)
        {
            elements.Add(Element(line, EvidenceKind.UndefinedProperty));
        }

        (IReadOnlyList<FindingEvidence> kept, int omitted) = EvidenceBuilder.Finish(elements);

        kept.Count.ShouldBe(200);
        omitted.ShouldBe(0);
        kept[^1].Truncated.ShouldBeFalse();
    }

    [Fact]
    public void Finish_TwoKindsOnOneLine_AreOrderedByTheirNameOrdinally()
    {
        // Elements of one line sort by the name of their kind: OperatingSystemEdge before UndefinedProperty.
        var elements = new List<FindingEvidence>
        {
            Element(7, EvidenceKind.UndefinedProperty),
            Element(7, EvidenceKind.OperatingSystemEdge),
        };

        (IReadOnlyList<FindingEvidence> ordered, _) = EvidenceBuilder.Finish(elements);

        ordered.Select(element => element.Kind).ShouldBe([EvidenceKind.OperatingSystemEdge, EvidenceKind.UndefinedProperty]);
    }

    private static FindingEvidence Build(
        IEnumerable<EvidenceSite>? sites = null,
        IEnumerable<string>? properties = null,
        IEnumerable<EvidenceEdge>? edges = null)
    {
        return EvidenceBuilder.Build(
            kind: EvidenceKind.UndefinedProperty,
            file: Source,
            line: 1,
            properties: properties ?? [],
            function: null,
            dimension: null,
            sites: sites ?? [],
            projects: [],
            edges: edges ?? []);
    }

    private static List<EvidenceSite> Sites(int count)
    {
        return [.. Enumerable.Range(1, count).Select(line => new EvidenceSite(Source, line))];
    }

    private static FindingEvidence Element(int line, EvidenceKind kind)
    {
        return new FindingEvidence(
            Kind: kind,
            File: Source,
            Line: line,
            Properties: [],
            Function: null,
            Dimension: null,
            Sites: [],
            SiteCount: 0,
            Projects: [],
            ProjectCount: 0,
            Edges: [],
            EdgeCount: 0,
            Truncated: false);
    }
}
