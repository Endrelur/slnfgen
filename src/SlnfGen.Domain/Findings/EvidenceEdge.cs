namespace SlnfGen.Domain.Findings;

/// <summary>
/// One edge of the project graph, from the project that holds the reference to the project it names.
/// </summary>
/// <param name="From">The project that holds the reference, relative to the solution folder.</param>
/// <param name="To">The project that the reference names, relative to the solution folder.</param>
public sealed record EvidenceEdge(string From, string To);
