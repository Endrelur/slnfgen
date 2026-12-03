namespace SlnfGen.Contracts.Solutions;

/// <summary>
/// A solution entry whose path is a web address, such as a web site that a solution starts from a local server. It is
/// not a project file, so it is not read and no filter lists it.
/// </summary>
/// <param name="Name">The name the solution gives the entry, or null when the format does not give one.</param>
/// <param name="Address">The address as the solution writes it.</param>
public sealed record SolutionWebSite(string? Name, string Address);
