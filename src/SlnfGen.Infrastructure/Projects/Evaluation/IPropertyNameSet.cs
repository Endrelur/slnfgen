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
}
