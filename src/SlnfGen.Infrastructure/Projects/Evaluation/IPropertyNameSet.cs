namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A set of property names, compared without case.
/// </summary>
internal interface IPropertyNameSet
{
    /// <summary>
    /// Tells whether the set holds a name.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <returns>True when the set holds the name.</returns>
    bool Contains(string name);

    /// <summary>
    /// Gets a value telling whether the set may hold the name of an item list, so that a check of the declared lists is needed.
    /// </summary>
    bool HasItemLists
    {
        get;
    }

    /// <summary>
    /// Tells whether the set holds the closure name of an item list, given the list's name without the prefix, so that a
    /// check of each declared item makes no string.
    /// </summary>
    /// <param name="itemName">The item name, such as AnalyzerReference.</param>
    /// <returns>True when the list is relevant.</returns>
    bool ContainsList(string itemName);

    /// <summary>
    /// Tells whether the set holds one of some lists. The set walks its own lists, which are few, rather than the declared ones.
    /// </summary>
    /// <param name="itemNames">The item names of the declared lists, without the prefix, compared without case.</param>
    /// <returns>True when one of the lists is relevant.</returns>
    bool ContainsAnyList(IReadOnlySet<string> itemNames);
}
