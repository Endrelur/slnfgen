using SlnfGen.Domain.Findings;

namespace SlnfGen.Application.Findings;

/// <summary>
/// Builds the evidence of a finding. It sorts the lists and cuts them at their caps, and it orders and caps the facts of a
/// finding, so that the JSON output is deterministic and bounded whatever the size of the solution.
/// </summary>
internal static class EvidenceBuilder
{
    /// <summary>
    /// The most sites of one property that an element lists.
    /// </summary>
    public const int MaxSites = 50;

    /// <summary>
    /// The most property names in one element, as many as sites: a construct that reads more is cut, sorted, with the truncated flag.
    /// </summary>
    public const int MaxProperties = 50;

    /// <summary>
    /// The most projects that an element lists.
    /// </summary>
    public const int MaxProjects = 20;

    /// <summary>
    /// The most edges that an element lists.
    /// </summary>
    public const int MaxEdges = 50;

    /// <summary>
    /// The most elements that a finding lists.
    /// </summary>
    public const int MaxElements = 200;

    private static readonly Comparer<EvidenceSite> SiteOrder = Comparer<EvidenceSite>.Create(CompareSites);
    private static readonly Comparer<EvidenceEdge> EdgeOrder = Comparer<EvidenceEdge>.Create(CompareEdges);
    private static readonly Comparer<FindingEvidence> ElementOrder = Comparer<FindingEvidence>.Create(CompareElements);

    /// <summary>
    /// Builds one element: the lists are sorted without repeats, cut at their caps, and counted before the cut.
    /// </summary>
    /// <param name="kind">The kind of the construct.</param>
    /// <param name="file">The file of the construct.</param>
    /// <param name="line">The line of the construct, or 0.</param>
    /// <param name="properties">The property names that the construct reads.</param>
    /// <param name="function">The function that is not supported, or null.</param>
    /// <param name="dimension">The dimension the construct depends on, or null.</param>
    /// <param name="sites">The sites that read a property.</param>
    /// <param name="projects">The projects whose evaluation reached the construct.</param>
    /// <param name="edges">The edges that the construct keeps or adds.</param>
    /// <param name="siteCount">The exact number of distinct sites, when the caller cut the list before it; null when the list is complete.</param>
    /// <returns>The element.</returns>
    public static FindingEvidence Build(
        EvidenceKind kind,
        string file,
        int line,
        IEnumerable<string> properties,
        string? function,
        EvidenceDimension? dimension,
        IEnumerable<EvidenceSite> sites,
        IEnumerable<string> projects,
        IEnumerable<EvidenceEdge> edges,
        int? siteCount = null)
    {
        List<string> names = [.. properties.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        List<EvidenceSite> siteList = [.. sites.Distinct().Order(SiteOrder)];
        // A construct can be reached by every project of a large solution. The count is taken over the distinct projects, and
        // the shown ones are the first in ordinal order (see Projects below).
        List<string> projectList = [.. projects.Distinct(StringComparer.Ordinal)];
        List<EvidenceEdge> edgeList = [.. edges.Distinct().Order(EdgeOrder)];
        int exactSites = siteCount ?? siteList.Count;
        bool truncated = names.Count > MaxProperties || exactSites > MaxSites || projectList.Count > MaxProjects || edgeList.Count > MaxEdges;
        return new FindingEvidence(
            Kind: kind,
            File: file,
            Line: line,
            Properties: [.. names.Take(MaxProperties)],
            Function: function,
            Dimension: dimension,
            Sites: [.. siteList.Take(MaxSites)],
            SiteCount: exactSites,
            Projects: [.. projectList.Order(StringComparer.Ordinal).Take(MaxProjects)],
            ProjectCount: projectList.Count,
            Edges: [.. edgeList.Take(MaxEdges)],
            EdgeCount: edgeList.Count,
            Truncated: truncated);
    }

    /// <summary>
    /// Orders the elements of a finding by file, line and kind, and keeps at most the element cap. The number of elements
    /// that are left out is returned as a count, so that the output can say how many were not shown.
    /// </summary>
    /// <param name="elements">The elements, in any order.</param>
    /// <returns>The kept elements, and the number of elements that were left out.</returns>
    public static (IReadOnlyList<FindingEvidence> Elements, int Omitted) Finish(IEnumerable<FindingEvidence> elements)
    {
        List<FindingEvidence> sorted = [.. elements.Distinct().Order(ElementOrder)];
        int omitted = Math.Max(0, sorted.Count - MaxElements);
        return ([.. sorted.Take(MaxElements)], omitted);
    }

    private static int CompareSites(EvidenceSite left, EvidenceSite right)
    {
        int file = string.CompareOrdinal(left.File, right.File);
        return file != 0 ? file : left.Line.CompareTo(right.Line);
    }

    private static int CompareEdges(EvidenceEdge left, EvidenceEdge right)
    {
        int from = string.CompareOrdinal(left.From, right.From);
        return from != 0 ? from : string.CompareOrdinal(left.To, right.To);
    }

    private static int CompareElements(FindingEvidence left, FindingEvidence right)
    {
        int file = string.CompareOrdinal(left.File, right.File);
        if (file != 0)
        {
            return file;
        }

        int line = left.Line.CompareTo(right.Line);
        return line != 0 ? line : string.CompareOrdinal(left.Kind.ToString(), right.Kind.ToString());
    }
}
