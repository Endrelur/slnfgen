namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// One entry of a named item list: a path, or a wildcard pattern that is expanded when a ProjectReference reads the list.
/// </summary>
/// <param name="Path">The full path, or the full pattern of a wildcard.</param>
/// <param name="Text">The entry as written, for the findings.</param>
/// <param name="IsWildcard">True when the entry is a pattern.</param>
/// <param name="Excludes">The full patterns that the pattern does not match: its Exclude and the later removals.</param>
/// <param name="IsCertain">False when a condition on the entry, or on a removal of it, could not be decided.</param>
internal readonly record struct ListEntry(string Path, string Text, bool IsWildcard, string[] Excludes, bool IsCertain);
