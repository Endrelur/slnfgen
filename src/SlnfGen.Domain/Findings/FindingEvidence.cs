namespace SlnfGen.Domain.Findings;

/// <summary>
/// One fact behind a finding: the construct, where it is, and what it depends on. A finding carries the facts that the
/// collector needs to attribute a miss or an extra, and nothing that a message does not already show.
/// </summary>
/// <param name="Kind">The kind of the construct.</param>
/// <param name="File">The file of the construct, as the findings show it.</param>
/// <param name="Line">The line of the construct, or 0 when it is not known.</param>
/// <param name="Properties">The property names that the construct reads, sorted.</param>
/// <param name="Function">The function that is not supported, or null.</param>
/// <param name="Dimension">The dimension the construct depends on, or null.</param>
/// <param name="Under">The dimension values under which the construct is undecided, as name=value pairs, sorted.</param>
/// <param name="Sites">The sites that read a property, sorted, at most the site cap.</param>
/// <param name="Projects">The projects whose evaluation reached the construct, sorted, at most the project cap.</param>
/// <param name="ProjectCount">The exact number of projects that reached the construct.</param>
/// <param name="Edges">The edges that the construct keeps or adds, sorted, at most the edge cap.</param>
/// <param name="EdgeCount">The exact number of edges.</param>
/// <param name="Truncated">True when one of the lists was cut at its cap.</param>
public sealed record FindingEvidence(
    EvidenceKind Kind,
    string File,
    int Line,
    IReadOnlyList<string> Properties,
    string? Function,
    EvidenceDimension? Dimension,
    IReadOnlyList<string> Under,
    IReadOnlyList<EvidenceSite> Sites,
    IReadOnlyList<string> Projects,
    int ProjectCount,
    IReadOnlyList<EvidenceEdge> Edges,
    int EdgeCount,
    bool Truncated);
