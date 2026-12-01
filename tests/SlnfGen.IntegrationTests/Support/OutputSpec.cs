namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// Where a filter file is written, relative to the configuration file.
/// </summary>
/// <param name="Directory">The folder of the filter file.</param>
internal sealed record OutputSpec(string Directory);
