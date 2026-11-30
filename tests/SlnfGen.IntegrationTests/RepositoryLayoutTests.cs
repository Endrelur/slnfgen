using Shouldly;
using SlnfGen.IntegrationTests.Support;
using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Checks that the integration test host can find the solution it drives and the built CLI that it runs.
/// </summary>
public sealed class RepositoryLayoutTests
{
    [Fact]
    [Trait("Category", "Integration")]
    public void RepositoryRootContainsTheSolutionFile()
    {
        File.Exists(Path.Combine(RepositoryLayout.Root, "global.json")).ShouldBeTrue();
        File.Exists(Path.Combine(RepositoryLayout.Root, "src", "SlnfGen.slnx")).ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void CliAssemblyIsBuiltBesideTheTests()
    {
        File.Exists(CliRunner.CliAssemblyPath).ShouldBeTrue(
            $"The CLI assembly is missing at {CliRunner.CliAssemblyPath}. Build src/SlnfGen.Cli first.");
    }
}
