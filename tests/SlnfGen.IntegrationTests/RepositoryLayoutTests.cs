using Shouldly;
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
        string? directory = AppContext.BaseDirectory;
        while (directory is not null && !File.Exists(Path.Combine(directory, "global.json")))
        {
            directory = Path.GetDirectoryName(directory);
        }

        directory.ShouldNotBeNull();
        File.Exists(Path.Combine(directory, "src", "SlnfGen.slnx")).ShouldBeTrue();
    }
}
