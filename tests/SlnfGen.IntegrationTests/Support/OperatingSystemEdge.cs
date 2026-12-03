namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// One GEN010 finding: a reference from a project to a target that exists only under some operating systems. GEN010 is reported once per
/// edge, not once per project that the edge reaches.
/// </summary>
/// <param name="Project">The project that holds the reference, relative to the solution folder.</param>
/// <param name="Target">The target of the reference, relative to the solution folder.</param>
internal sealed record OperatingSystemEdge(string Project, string Target);
