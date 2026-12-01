namespace SlnfGen.Domain.Filters;

/// <summary>
/// One include or exclude entry of a filter: what to match and whether the matched projects bring their
/// dependencies with them.
/// </summary>
/// <param name="Pattern">A project name, a project path, or a glob that matches project paths.</param>
/// <param name="WithDependencies">True to add the transitive dependencies of each matched project.</param>
public sealed record SelectionRule(string Pattern, bool WithDependencies);
