namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The result of one run of the build on a solution with one filter per start: the members of each start's filter, and the GEN010
/// edges of the run.
/// </summary>
/// <param name="Closures">The members of each start's filter, keyed by the start, as paths relative to the solution folder.</param>
/// <param name="OperatingSystemEdges">The GEN010 findings: the edges that exist only under some operating systems.</param>
internal sealed record FilterClosureRun(
    Dictionary<string, HashSet<string>> Closures,
    IReadOnlyList<OperatingSystemEdge> OperatingSystemEdges);
