using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Runs the shared repository checks on dotnet/iot, a pinned repository with no single solution. Its solution is generated from
/// every project under the checkout, and its device projects import their references from Directory.Build.props.
/// </summary>
[Trait("Category", "Integration")]
[Trait("Repo", "iot")]
public sealed class IotIntegrationTests() : RepositoryIntegrationTests("iot");
