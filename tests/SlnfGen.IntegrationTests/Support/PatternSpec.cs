namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// One project pattern in an include or exclude list.
/// </summary>
/// <param name="Project">A project name, a path, or a glob.</param>
/// <param name="WithDependencies">True when the project references of the matched projects are added too.</param>
internal sealed record PatternSpec(string Project, bool WithDependencies);
