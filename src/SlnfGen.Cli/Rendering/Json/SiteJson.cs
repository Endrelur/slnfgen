namespace SlnfGen.Cli.Rendering.Json;

/// <summary>
/// A site of a property as the JSON output shows it.
/// </summary>
/// <param name="File">The file of the site.</param>
/// <param name="Line">The line of the site, or 0 when it is not known.</param>
internal sealed record SiteJson(string File, int Line);
