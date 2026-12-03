namespace SlnfGen.Domain.Findings;

/// <summary>
/// A dimension of the evaluation and the values that the construct depends on.
/// </summary>
/// <param name="Name">The dimension: os, configuration, platform or targetFramework.</param>
/// <param name="Values">The values of the dimension, sorted.</param>
public sealed record EvidenceDimension(string Name, IReadOnlyList<string> Values);
