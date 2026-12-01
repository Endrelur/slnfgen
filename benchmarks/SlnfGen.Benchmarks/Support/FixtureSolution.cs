namespace SlnfGen.Benchmarks.Support;

/// <summary>
/// One pinned fixture: the root solution, the central project that the filters start from, and the property values.
/// </summary>
/// <param name="Name">The fixture name, such as sdk.</param>
/// <param name="SolutionPath">The full path of the root solution inside the checkout.</param>
/// <param name="CentralProject">The project that the closure filters start from.</param>
/// <param name="Properties">The property values as fixtures.json states them, relative to the solution folder.</param>
internal sealed record FixtureSolution(
    string Name,
    string SolutionPath,
    string CentralProject,
    IReadOnlyDictionary<string, string> Properties);
