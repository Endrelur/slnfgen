namespace SlnfGen.Domain.Filters;

/// <summary>
/// Describes how a generated filter compares with the file already on disk, so the output can say what changes.
/// </summary>
public enum FilterChangeKind
{
    /// <summary>
    /// No filter file exists yet, so one would be created.
    /// </summary>
    New,

    /// <summary>
    /// The existing file already matches the generated content.
    /// </summary>
    Unchanged,

    /// <summary>
    /// The existing file differs from the generated content.
    /// </summary>
    Changed,
}
