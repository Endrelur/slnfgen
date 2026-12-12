namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The action of a ProjectReference item.
/// </summary>
internal enum ItemAction
{
    /// <summary>
    /// The item adds a reference, with an Include.
    /// </summary>
    Include,

    /// <summary>
    /// The item changes the metadata of earlier items, with an Update. It does not change the references.
    /// </summary>
    Update,

    /// <summary>
    /// The item removes earlier references, with a Remove.
    /// </summary>
    Remove,

    /// <summary>
    /// The item has none of Include, Update or Remove.
    /// </summary>
    Missing,
}
