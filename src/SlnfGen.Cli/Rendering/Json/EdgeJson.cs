namespace SlnfGen.Cli.Rendering.Json;

/// <summary>
/// An edge as the JSON output shows it.
/// </summary>
/// <param name="From">The project that holds the reference.</param>
/// <param name="To">The project that the reference names.</param>
internal sealed record EdgeJson(string From, string To);
