namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The solution section of a filter file: the path of the solution, relative to the filter file, and the projects it lists.
/// </summary>
/// <param name="Path">The solution path with Windows separators, relative to the filter file.</param>
/// <param name="Projects">The project paths with Windows separators, relative to the solution folder.</param>
internal sealed record SlnfSolution(string Path, IReadOnlyList<string> Projects);
