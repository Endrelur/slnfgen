namespace SlnfGen.Contracts.Filters;

/// <summary>
/// Tells whether a filter write changed the file on disk, so that the report can show what was actually written.
/// </summary>
public enum WriteOutcome
{
    /// <summary>
    /// The file was created or its content was replaced.
    /// </summary>
    Written,

    /// <summary>
    /// The file already had the same content, so it was left alone.
    /// </summary>
    Unchanged,
}
