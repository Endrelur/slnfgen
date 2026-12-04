namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The named item lists of one evaluation, with the bounds that keep a hostile file from making them grow or cost without
/// limit. A list is never shared between projects or evaluations.
/// </summary>
internal sealed class NamedItemLists
{
    /// <summary>
    /// The most entries that the lists of one evaluation receive in all, the same cap as for the matches of one wildcard. A
    /// list that would pass it is emptied and not decided.
    /// </summary>
    public const int MaxEntries = 50_000;

    /// <summary>
    /// The most comparisons of an entry with a pattern that the removals and excludes of one evaluation make.
    /// </summary>
    public const int MaxComparisons = 1_000_000;

    /// <summary>
    /// The most patterns that one wildcard entry excludes, its own Exclude and the later removals together.
    /// </summary>
    public const int MaxExcludesPerEntry = 256;

    /// <summary>
    /// The most patterns that the wildcard entries of one evaluation store as excludes in all, the same as the comparison budget:
    /// each stored pattern costs at least one comparison when the entry is read. An entry past it keeps no new excludes.
    /// </summary>
    public const int MaxStoredExcludes = 1_000_000;

    private static readonly List<ListEntry> NoEntries = [];

    private readonly Dictionary<string, List<ListEntry>> lists = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> tooLarge = new(StringComparer.OrdinalIgnoreCase);
    private int entriesAdded;
    private int comparisons;
    private int storedExcludes;

    /// <summary>
    /// Gets the entries of a list, in the order they were added; none for a list that no item declared.
    /// </summary>
    /// <param name="name">The name of the list.</param>
    /// <returns>The entries. The caller does not change them.</returns>
    public IReadOnlyList<ListEntry> EntriesOf(string name)
    {
        return lists.TryGetValue(name, out List<ListEntry>? entries) ? entries : NoEntries;
    }

    /// <summary>
    /// Tells whether a list passed the entry cap, so it holds nothing that can be trusted.
    /// </summary>
    /// <param name="name">The name of the list.</param>
    /// <returns>True when the list is not decided.</returns>
    public bool IsTooLarge(string name)
    {
        return tooLarge.Contains(name);
    }

    /// <summary>
    /// Adds entries at the end of a list, unless that passes the cap; then the list is emptied and stays empty.
    /// </summary>
    /// <param name="name">The name of the list.</param>
    /// <param name="added">The entries.</param>
    /// <returns>False when the list is beyond the cap.</returns>
    public bool TryAdd(string name, List<ListEntry> added)
    {
        if (tooLarge.Contains(name))
        {
            return false;
        }

        if (added.Count > MaxEntries - entriesAdded)
        {
            tooLarge.Add(name);
            lists.Remove(name);
            return false;
        }

        entriesAdded += added.Count;
        if (!lists.TryGetValue(name, out List<ListEntry>? entries))
        {
            entries = [];
            lists.Add(name, entries);
        }

        entries.AddRange(added);
        return true;
    }

    /// <summary>
    /// Replaces the entries of a list after a removal; the removal never adds entries.
    /// </summary>
    /// <param name="name">The name of the list.</param>
    /// <param name="entries">The entries that are left, changed in place where a removal touched them.</param>
    public void Replace(string name, List<ListEntry> entries)
    {
        if (lists.ContainsKey(name))
        {
            lists[name] = entries;
        }
    }

    /// <summary>
    /// Spends comparisons from the budget of the evaluation.
    /// </summary>
    /// <param name="count">The comparisons that the next step makes.</param>
    /// <returns>False when the budget does not cover them; nothing is spent then.</returns>
    public bool TrySpend(int count)
    {
        if (count > MaxComparisons - comparisons)
        {
            return false;
        }

        comparisons += count;
        return true;
    }

    /// <summary>
    /// Spends stored exclude patterns from the budget of the evaluation.
    /// </summary>
    /// <param name="count">The patterns that the next copy of an entry's excludes stores.</param>
    /// <returns>False when the budget does not cover them; nothing is spent then.</returns>
    public bool TryStore(int count)
    {
        if (count > MaxStoredExcludes - storedExcludes)
        {
            return false;
        }

        storedExcludes += count;
        return true;
    }
}
