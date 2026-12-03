using SlnfGen.Cli.Rendering.Json;
using SlnfGen.Domain.Findings;
using Shouldly;
using System.Text.Json.Nodes;
using Xunit;

namespace SlnfGen.Cli.Tests.Rendering;

/// <summary>
/// Checks the evidence array of a finding in the JSON output: the elements come first, and the count of the elements that were
/// left out follows them as a marker that is not an element.
/// </summary>
public sealed class FindingJsonEvidenceTests
{
    [Fact]
    public void Evidence_WithNoneOmitted_HasNoMarker()
    {
        Finding finding = FindingWith(omitted: 0);

        IReadOnlyList<JsonNode> evidence = FindingJson.From(finding).Evidence!;

        evidence.Count.ShouldBe(2);
        evidence.All(element => element!.AsObject().ContainsKey("file")).ShouldBeTrue();
    }

    [Fact]
    public void Evidence_WithOmitted_EndsWithTheMarkerAndItsExactCount()
    {
        Finding finding = FindingWith(omitted: 5);

        IReadOnlyList<JsonNode> evidence = FindingJson.From(finding).Evidence!;

        evidence.Count.ShouldBe(3);
        evidence[^1]!.ToJsonString().ShouldBe("{\"kind\":\"truncated\",\"omitted\":5}");
        evidence[^2]!.AsObject().ContainsKey("truncated").ShouldBeTrue();
    }

    private static Finding FindingWith(int omitted)
    {
        FindingEvidence first = Element(line: 1, truncated: false);
        FindingEvidence second = Element(line: 2, truncated: true);
        return new Finding(
            Id: "GEN006",
            Severity: Severity.Warning,
            Message: "message",
            Hint: null,
            Details: null,
            Evidence: [first, second],
            EvidenceOmitted: omitted);
    }

    private static FindingEvidence Element(int line, bool truncated)
    {
        return new FindingEvidence(
            Kind: EvidenceKind.UndecidedCondition,
            File: "src/A/A.csproj",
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
            Truncated: truncated);
    }
}
