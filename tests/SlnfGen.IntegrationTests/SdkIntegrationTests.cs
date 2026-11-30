using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Runs the shared repository checks on dotnet/sdk, the repository that runs on every pull request.
/// </summary>
[Trait("Category", "Integration")]
[Trait("Repo", "sdk")]
public sealed class SdkIntegrationTests() : RepositoryIntegrationTests("sdk");
