using SlnfGen.Domain.Findings;

namespace SlnfGen.Application.Findings;

/// <summary>
/// Limits how many findings a report lists, so that a large input cannot make an unbounded report.
/// </summary>
internal static class FindingCap
{
    /// <summary>
    /// The most findings of one identifier and severity that the selection of one filter lists.
    /// </summary>
    public const int SelectionLimit = 25;

    /// <summary>
    /// The most findings of one identifier and severity that the graph of one solution lists.
    /// </summary>
    public const int GraphLimit = 1000;

    /// <summary>
    /// Keeps the first findings of each identifier and severity, and adds one summary per group that was cut.
    /// </summary>
    /// <param name="findings">The findings in the order they were produced.</param>
    /// <param name="limit">The most findings of one identifier and severity that are kept.</param>
    /// <param name="scope">What the findings belong to, such as "filter 'App'", for the summary text.</param>
    /// <param name="summaryHint">The hint of each summary, which says how to see the rest.</param>
    /// <returns>The kept findings, then one summary per cut group in the order each group was first seen.</returns>
    public static IReadOnlyList<Finding> Limit(
        IEnumerable<Finding> findings,
        int limit,
        string scope,
        string summaryHint)
    {
        List<Finding> kept = [];
        List<(string Id, Severity Severity)> groupsInOrder = [];
        Dictionary<(string Id, Severity Severity), GroupCount> countsByGroup = [];
        foreach (Finding finding in findings)
        {
            (string Id, Severity Severity) group = (finding.Id, finding.Severity);
            if (!countsByGroup.TryGetValue(group, out GroupCount? count))
            {
                count = new GroupCount();
                countsByGroup.Add(group, count);
                groupsInOrder.Add(group);
            }

            if (count.Kept < limit)
            {
                kept.Add(finding);
                count.Kept++;
            }
            else
            {
                count.Omitted++;
            }
        }

        foreach ((string Id, Severity Severity) group in groupsInOrder)
        {
            int omitted = countsByGroup[group].Omitted;
            if (omitted > 0)
            {
                kept.Add(Summary(group.Id, group.Severity, omitted, scope, summaryHint));
            }
        }

        return kept;
    }

    /// <summary>
    /// Counts the findings of one identifier and severity that are kept and that are left out.
    /// </summary>
    private sealed class GroupCount
    {
        public int Kept
        {
            get; set;
        }

        public int Omitted
        {
            get; set;
        }
    }

    private static Finding Summary(string id, Severity severity, int omitted, string scope, string summaryHint)
    {
        return new Finding(
            Id: id,
            Severity: severity,
            Message: $"{omitted} more {id} findings for {scope} were left out.",
            Hint: summaryHint);
    }
}
