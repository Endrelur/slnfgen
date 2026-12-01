using Shouldly;
using SlnfGen.IntegrationTests.Support;

namespace SlnfGen.IntegrationTests.Checks;

/// <summary>
/// The integration checks of the --diff mode, which compares the filters with the files on disk.
/// </summary>
internal static class DiffChecks
{
    /// <summary>
    /// Checks the --diff mode on a real repository: before any file is written every filter is new or unchanged, and after a
    /// real generate a second run reports every filter as unchanged.
    /// </summary>
    /// <param name="repositoryName">The fixture to run against.</param>
    public static void DiffIsNewOrUnchangedBeforeAndUnchangedAfterGenerate(string repositoryName)
    {
        using var scenario = RepositoryScenario.Open(repositoryName);

        CliRun preview = scenario.RunWithConfig("generate", "--diff", "--dry-run", "--format", "json", "--no-animation");

        preview.ExitCode.ShouldBe(ToolExitCodes.Success);
        JsonReport.Read<GenerateReport>(preview.StandardOutput).Filters
            .ShouldAllBe(filter => filter.Change == "new" || filter.Change == "unchanged", "every filter must be new or unchanged before a write");

        scenario.GenerateJson();
        CliRun again = scenario.RunWithConfig("generate", "--diff", "--format", "json", "--no-animation");

        again.ExitCode.ShouldBe(ToolExitCodes.Success);
        JsonReport.Read<GenerateReport>(again.StandardOutput).Filters
            .ShouldAllBe(filter => filter.Change == "unchanged", "a second run after a real generate changes nothing");
    }
}
