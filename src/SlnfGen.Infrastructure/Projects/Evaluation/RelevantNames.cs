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

    /// <summary>
    /// Gets the number of names.
    /// </summary>
    public int Count => names.Count;

    /// <inheritdoc/>
    public bool HasItemLists => hasItemLists;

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
}
