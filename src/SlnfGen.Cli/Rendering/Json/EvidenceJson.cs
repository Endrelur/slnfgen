using SlnfGen.Domain.Findings;

namespace SlnfGen.Cli.Rendering.Json;

/// <summary>
/// One fact behind a finding as the JSON output shows it. Every field is present, and a field that does not apply is null or empty.
/// </summary>
/// <param name="Kind">The kind of the construct, in camel case, such as undecidedCondition.</param>
/// <param name="File">The file of the construct.</param>
/// <param name="Line">The line of the construct, or 0 when it is not known.</param>
/// <param name="Properties">The property names that the construct reads, sorted.</param>
/// <param name="Function">The function that is not supported, or null.</param>
/// <param name="Dimension">The dimension the construct depends on, or null.</param>
/// <param name="Under">The dimension values under which the construct is undecided, as name=value pairs.</param>
/// <param name="Sites">The sites that read a property, at most 50.</param>
/// <param name="Projects">The projects whose evaluation reached the construct, at most 20.</param>
/// <param name="ProjectCount">The exact number of projects.</param>
/// <param name="Edges">The edges that the construct keeps or adds, at most 50.</param>
/// <param name="EdgeCount">The exact number of edges.</param>
/// <param name="Truncated">True when a list was cut at its cap.</param>
internal sealed record EvidenceJson(
    string Kind,
    string File,
    int Line,
    IReadOnlyList<string> Properties,
    string? Function,
    DimensionJson? Dimension,
    IReadOnlyList<string> Under,
    IReadOnlyList<SiteJson> Sites,
    IReadOnlyList<string> Projects,
    int ProjectCount,
    IReadOnlyList<EdgeJson> Edges,
    int EdgeCount,
    bool Truncated)
{
    /// <summary>
    /// Converts one fact to its JSON shape.
    /// </summary>
    /// <param name="evidence">The fact to convert.</param>
    /// <returns>The JSON shape of the fact.</returns>
    public static EvidenceJson From(FindingEvidence evidence)
    {
        return new EvidenceJson(
            Kind: KindName(evidence.Kind),
            File: evidence.File,
            Line: evidence.Line,
            Properties: evidence.Properties,
            Function: evidence.Function,
            Dimension: evidence.Dimension is null ? null : new DimensionJson(evidence.Dimension.Name, evidence.Dimension.Values),
            Under: evidence.Under,
            Sites: [.. evidence.Sites.Select(site => new SiteJson(site.File, site.Line))],
            Projects: evidence.Projects,
            ProjectCount: evidence.ProjectCount,
            Edges: [.. evidence.Edges.Select(edge => new EdgeJson(edge.From, edge.To))],
            EdgeCount: evidence.EdgeCount,
            Truncated: evidence.Truncated);
    }

    private static string KindName(EvidenceKind kind)
    {
        return kind switch
        {
            EvidenceKind.UndecidedCondition => "undecidedCondition",
            EvidenceKind.UnsupportedFunction => "unsupportedFunction",
            EvidenceKind.UnsupportedConstruct => "unsupportedConstruct",
            EvidenceKind.UndefinedProperty => "undefinedProperty",
            EvidenceKind.UnreadImport => "unreadImport",
            EvidenceKind.ImportLimit => "importLimit",
            EvidenceKind.WildcardLimit => "wildcardLimit",
            EvidenceKind.DimensionLimit => "dimensionLimit",
            EvidenceKind.OperatingSystemEdge => "operatingSystemEdge",
            EvidenceKind.SolutionEntry => "solutionEntry",
            EvidenceKind.SdkNotRead => "sdkNotRead",
            EvidenceKind.UnreadableProject => "unreadableProject",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The evidence kind has no JSON name."),
        };
    }
}
