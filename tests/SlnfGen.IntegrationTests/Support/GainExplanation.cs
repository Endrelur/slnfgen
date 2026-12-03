namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// Decides whether a member that a filter gains is explained (accuracy-gaps T3, scenario 70). A gain is explained when the reference closure
/// has it, or when a GEN010 edge explains it: the edge's project is in the start's closure, and the member is the edge's target or is in the
/// closure of that target. A gain that neither explains is an extra, and the check fails on it.
/// </summary>
internal static class GainExplanation
{
    /// <summary>
    /// Tells whether a gained member of a start is explained.
    /// </summary>
    /// <param name="start">The start whose filter gains the member.</param>
    /// <param name="member">The gained member.</param>
    /// <param name="referenceMembers">The members of the reference closure of the start.</param>
    /// <param name="closures">The members of each start's filter.</param>
    /// <param name="edges">The GEN010 edges of the run.</param>
    /// <returns>True when the reference closure has the member, or a GEN010 edge explains it.</returns>
    public static bool IsExplained(
        string start,
        string member,
        IReadOnlySet<string> referenceMembers,
        IReadOnlyDictionary<string, HashSet<string>> closures,
        IReadOnlyList<OperatingSystemEdge> edges)
    {
        if (referenceMembers.Contains(member))
        {
            return true;
        }

        HashSet<string> startClosure = closures[start];
        foreach (OperatingSystemEdge edge in edges)
        {
            if (!startClosure.Contains(edge.Project))
            {
                continue;
            }

            if (string.Equals(member, edge.Target, StringComparison.Ordinal))
            {
                return true;
            }

            if (closures.TryGetValue(edge.Target, out HashSet<string>? targetClosure) && targetClosure.Contains(member))
            {
                return true;
            }
        }

        return false;
    }
}
