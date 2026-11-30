using Shouldly;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Checks that the integration test host can find the solution it will drive.
/// </summary>
public sealed class RepositoryLayoutTests
{
    [Fact]
    [Trait("Category", "Integration")]
    public void RepositoryRootContainsTheSolutionFile()
    {
        File.Exists(RepositoryFiles.PathOf("src", "SlnfGen.slnx")).ShouldBeTrue();
    }
}
