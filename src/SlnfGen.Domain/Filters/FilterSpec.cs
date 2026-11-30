namespace SlnfGen.Domain.Filters;

/// <summary>
/// A filter as the user defined it in the configuration, before any project has been selected.
/// </summary>
/// <param name="Name">The unique name of the filter, used in messages and in the default file name.</param>
/// <param name="Solution">The solution this filter uses, or null to use the configuration default.</param>
/// <param name="Output">Where the generated filter file is written.</param>
/// <param name="Include">The rules that select the starting projects. An empty list selects every project.</param>
/// <param name="Exclude">The rules that remove projects after inclusion. Exclusion always wins.</param>
public sealed record FilterSpec(
    string Name,
    string? Solution,
    OutputSpec Output,
    IReadOnlyList<SelectionRule> Include,
    IReadOnlyList<SelectionRule> Exclude);
