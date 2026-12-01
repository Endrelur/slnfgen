namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// One filter of the configuration: its name, where its file goes, and the project patterns that select its projects.
/// </summary>
/// <param name="Name">The unique name of the filter.</param>
/// <param name="Output">Where the filter file goes, or null for the default folder and file name.</param>
/// <param name="Include">The patterns that start the filter, or null to start from every project.</param>
/// <param name="Exclude">The patterns that remove projects from the filter, or null for none.</param>
internal sealed record FilterSpec(
    string Name,
    OutputSpec? Output,
    IReadOnlyList<PatternSpec>? Include,
    IReadOnlyList<PatternSpec>? Exclude);
