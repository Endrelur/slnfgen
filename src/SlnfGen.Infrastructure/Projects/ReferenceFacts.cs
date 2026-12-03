using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Puts the facts of a project in one order, whatever the order in which its evaluations met them and whichever thread read
/// the project first, so that the evidence is the same in a serial and a parallel run.
/// </summary>
internal static class ReferenceFacts
{
    /// <summary>
    /// Sorts the facts by file, line, kind, names, function and target, and drops a fact that equals the one before it.
    /// </summary>
    /// <param name="facts">The facts of a project, each instance once.</param>
    /// <returns>The facts in order, without repeats.</returns>
    public static IReadOnlyList<ReferenceFact> Ordered(List<ReferenceFact> facts)
    {
        if (facts.Count < 2)
        {
            return facts;
        }

        facts.Sort(Compare);
        List<ReferenceFact> distinct = new(facts.Count) { facts[0] };
        for (int index = 1; index < facts.Count; index++)
        {
            if (Compare(distinct[^1], facts[index]) != 0)
            {
                distinct.Add(facts[index]);
            }
        }

        return distinct;
    }

    private static int Compare(ReferenceFact left, ReferenceFact right)
    {
        if (ReferenceEquals(left, right))
        {
            return 0;
        }

        int order = string.CompareOrdinal(left.File, right.File);
        if (order == 0)
        {
            order = left.Line.CompareTo(right.Line);
        }

        if (order == 0)
        {
            order = left.Construct.CompareTo(right.Construct);
        }

        if (order == 0)
        {
            order = CompareNames(left.Names, right.Names);
        }

        if (order == 0)
        {
            order = string.CompareOrdinal(left.Function, right.Function);
        }

        if (order == 0)
        {
            order = string.CompareOrdinal(left.Target, right.Target);
        }

        return order == 0 ? string.CompareOrdinal(left.DimensionName, right.DimensionName) : order;
    }

    private static int CompareNames(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        for (int index = 0; index < left.Count && index < right.Count; index++)
        {
            int order = string.CompareOrdinal(left[index], right[index]);
            if (order != 0)
            {
                return order;
            }
        }

        return left.Count.CompareTo(right.Count);
    }
}
