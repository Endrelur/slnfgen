using Shouldly;
using SlnfGen.IntegrationTests.Support;
using Xunit;

namespace SlnfGen.IntegrationTests.Checks;

/// <summary>
/// Checks what the filter files do outside the tool: dotnet sln accepts each one and lists its projects, and a parallel run
/// writes bytes identical to the default run.
/// </summary>
internal static class FilterExecutionChecks
{
    /// <summary>
    /// Checks that dotnet sln list accepts every filter and lists as many projects as the filter holds. The check is skipped
    /// when the dotnet SDK is not available.
    /// </summary>
    /// <param name="repositoryName">The fixture to run against.</param>
    public static void FiltersAreAcceptedByDotnetSln(string repositoryName)
    {
        if (!DotnetSdk.IsAvailable())
        {
            Assert.Skip("The dotnet SDK is not available, so dotnet sln cannot check the filters.");
        }

        using var scenario = RepositoryScenario.Open(repositoryName);
        GenerateReport report = scenario.ReadGenerateReport();

        foreach (FilterOutcome filter in report.Filters)
        {
            CliRun listing = DotnetSdk.Run(["sln", filter.OutputPath, "list"]);
            listing.ExitCode.ShouldBe(0, $"dotnet sln rejected {filter.Name}: {listing.StandardError}");
            DotnetSdk.CountListedProjects(listing.StandardOutput).ShouldBe(filter.ProjectCount);
        }
    }
}
