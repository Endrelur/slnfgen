namespace SlnfGen.Infrastructure.Solutions;

/// <summary>
/// One entry of a solution as its file writes it, before it is split into project files and web sites.
/// </summary>
/// <param name="Path">The Path of the entry as the solution writes it, with either separator, or an address.</param>
/// <param name="Name">The name the solution gives the entry, or null when the format does not give one.</param>
internal sealed record SolutionEntry(string Path, string? Name);
