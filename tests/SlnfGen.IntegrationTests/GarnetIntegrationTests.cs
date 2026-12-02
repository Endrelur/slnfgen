using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Runs the shared repository checks on microsoft/garnet, a pinned repository whose projects import a shared project from
/// Directory.Build.targets.
/// </summary>
[Trait("Category", "Integration")]
[Trait("Repo", "garnet")]
public sealed class GarnetIntegrationTests() : RepositoryIntegrationTests("garnet");
