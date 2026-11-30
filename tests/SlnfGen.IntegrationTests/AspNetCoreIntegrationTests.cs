using SlnfGen.IntegrationTests.Support;
using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Runs the shared repository checks on dotnet/aspnetcore. Its RepoRoot references depend on a defect that is open, so the
/// dependency-edge comparison with the oracle is skipped with the defect named.
/// </summary>
[Trait("Category", "Integration")]
[Trait("Repo", "aspnetcore")]
public sealed class AspNetCoreIntegrationTests() : RepositoryIntegrationTests("aspnetcore")
{
    /// <summary>
    /// Gets the defect that keeps the dependency edges of aspnetcore out of the oracle comparison.
    /// </summary>
    protected override string? KnownDependencyIssue => KnownIssues.RepoRootTrailingSeparator;
}
