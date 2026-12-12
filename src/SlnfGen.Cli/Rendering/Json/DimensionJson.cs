namespace SlnfGen.Cli.Rendering.Json;

/// <summary>
/// A dimension of the evaluation as the JSON output shows it.
/// </summary>
/// <param name="Name">The dimension: os, configuration, platform or targetFramework.</param>
/// <param name="Values">The values of the dimension.</param>
internal sealed record DimensionJson(string Name, IReadOnlyList<string> Values);
