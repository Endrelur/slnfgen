namespace SlnfGen.Domain.Projects;

/// <summary>
/// A fact about a construct that the evaluation met, kept beside the findings so that the evidence of a finding can name the
/// sites, the function, the dimension and the edges. A fact never produces a finding by itself.
/// </summary>
/// <param name="Construct">The kind of the construct the fact belongs to, which is the kind of its finding.</param>
/// <param name="File">The file of the construct, as the findings show it.</param>
/// <param name="Line">The line of the construct, or 0 when it is not known.</param>
/// <param name="Names">The property names the construct reads, or the name of the construct such as a pattern.</param>
/// <param name="Function">The function the construct calls that is not supported, or null.</param>
/// <param name="Target">The project the construct adds an edge to, relative to the solution folder, or null.</param>
/// <param name="DimensionName">The dimension the construct depends on, or null.</param>
/// <param name="DimensionValues">The values of that dimension under which the construct applies, or null.</param>
public sealed record ReferenceFact(
    UnresolvedReferenceKind Construct,
    string File,
    int Line,
    IReadOnlyList<string> Names,
    string? Function = null,
    string? Target = null,
    string? DimensionName = null,
    IReadOnlyList<string>? DimensionValues = null);
