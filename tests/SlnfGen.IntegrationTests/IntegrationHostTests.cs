using Shouldly;
using SlnfGen.IntegrationTests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Checks that the integration test host can find the solution it drives and the built CLI that it runs.
/// </summary>
public sealed class IntegrationHostTests
{
    [Fact]
    [Trait("Category", "Integration")]
    public void RepositoryRootContainsTheSolutionFile()
    {
        File.Exists(RepositoryFiles.PathOf("global.json")).ShouldBeTrue();
        File.Exists(RepositoryFiles.PathOf("src", "SlnfGen.slnx")).ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void CliAssemblyIsBuiltBesideTheTests()
    {
        File.Exists(CliRunner.CliAssemblyPath).ShouldBeTrue(
            $"The CLI assembly is missing at {CliRunner.CliAssemblyPath}. Build src/SlnfGen.Cli first.");
    }
}
