namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The property names that can change a ProjectReference edge of a project: the slice keeps only the definitions of these
/// names. One instance is shared by every project that has the same set, so that the slices made for it are shared too.
/// </summary>
/// <param name="names">The names, compared without case sensitivity.</param>
/// <param name="allItemLists">True when every item list is relevant, as when every property name is.</param>
internal sealed class RelevantNames(IReadOnlySet<string> names, bool allItemLists = false) : IPropertyNameSet
{
    private readonly bool hasItemLists = allItemLists || names.Any(ItemListNames.IsListName);
    private readonly HashSet<string> lists = ListsOf(names);

    /// <summary>
    /// Gets the number of names.
    /// </summary>
    public int Count => names.Count;

    /// <inheritdoc/>
    public bool HasItemLists => hasItemLists;

    /// <inheritdoc/>
    public bool ContainsList(string itemName)
    {
        return allItemLists || lists.Contains(itemName);
    }

    /// <inheritdoc/>
    public bool ContainsAnyList(IReadOnlySet<string> itemNames)
    {
        if (allItemLists)
        {
            return itemNames.Count > 0;
        }

        foreach (string list in lists)
        {
            if (itemNames.Contains(list))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Tells whether a name is relevant.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <returns>True when the slice keeps the definitions of the name.</returns>
    public bool Contains(string name)
    {
        return names.Contains(name) || (allItemLists && ItemListNames.IsListName(name));
    }

    /// <summary>
    /// Makes the set that holds these names and some more.
    /// </summary>
    /// <param name="more">The names to add.</param>
    /// <returns>The larger set.</returns>
    public RelevantNames With(IEnumerable<string> more)
    {
        HashSet<string> all = new(names, StringComparer.OrdinalIgnoreCase);
        all.UnionWith(more);
        return new RelevantNames(all, allItemLists);
    }

    private static HashSet<string> ListsOf(IReadOnlySet<string> names)
    {
        HashSet<string> found = new(StringComparer.OrdinalIgnoreCase);
        foreach (string name in names)
        {
            if (ItemListNames.IsListName(name))
            {
                found.Add(name[1..]);
            }
        }

        return found;
    }
}
