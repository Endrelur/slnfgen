using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Runs the shared repository checks on dotnet/roslyn, the repository that runs only when the heavy workflow is dispatched.
/// </summary>
[Trait("Category", "Integration")]
[Trait("Repo", "roslyn")]
public sealed class RoslynIntegrationTests() : RepositoryIntegrationTests("roslyn");
