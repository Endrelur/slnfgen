using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Runs the shared repository checks on dotnet/aspnetcore. Its RepoRoot references resolve against the configuration folder.
/// </summary>
[Trait("Category", "Integration")]
[Trait("Repo", "aspnetcore")]
public sealed class AspNetCoreIntegrationTests() : RepositoryIntegrationTests("aspnetcore");
