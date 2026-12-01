namespace SlnfGen.Domain.Projects;

/// <summary>
/// Names why a project reference could not become a project path. The kind lets the application decide how serious the
/// finding is, so an imported file that is not read is information and not a warning.
/// </summary>
public enum UnresolvedReferenceKind
{
    /// <summary>
    /// The reference sits in an imported file, which the reader does not open.
    /// </summary>
    Import,

    /// <summary>
    /// The reference uses a property that has no value.
    /// </summary>
    UndefinedProperty,

    /// <summary>
    /// The reference uses an item transform, which is not evaluated.
    /// </summary>
    ItemTransform,

    /// <summary>
    /// The reference uses a wildcard, which is not expanded.
    /// </summary>
    Wildcard,

    /// <summary>
    /// The element is an Update or Remove item, which the reader does not apply.
    /// </summary>
    UpdateOrRemove,

    /// <summary>
    /// The reference has a condition, which is not evaluated. The reference is still used.
    /// </summary>
    Condition,

    /// <summary>
    /// The reference has no usable Include, because the attribute is missing or empty.
    /// </summary>
    MissingInclude,
    /// <summary>
    /// The reference is longer than <see cref="ReferenceText.MaxFollowedLength"/> after property expansion, so it is not
    /// followed.
    /// </summary>
    TooLong,
}
