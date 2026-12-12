using Shouldly;
using SlnfGen.IntegrationTests.Support;

namespace SlnfGen.IntegrationTests.Checks;

/// <summary>
/// Checks the commands that run the CLI as a user does: a generate run with JSON output, the --check drift exit, and doctor.
/// </summary>
internal static class RunChecks
{
    /// <summary>
    /// Checks that generate exits with zero, writes nothing to standard error, and lists the four filters in configuration order.
    /// </summary>
    /// <param name="repositoryName">The fixture to run against.</param>
    public static void GenerateExitsWithZeroAndListsTheFilters(string repositoryName)
    {
        using var scenario = RepositoryScenario.Open(repositoryName);

        CliRun run = scenario.GenerateJson();

        run.ExitCode.ShouldBe(ToolExitCodes.Success);
        run.StandardError.ShouldBeEmpty();
        GenerateReport report = JsonReport.Read<GenerateReport>(run.StandardOutput);
        report.Filters.Select(filter => filter.Name).ShouldBe(StandardFilters.Names);
    }

    /// <summary>
    /// Checks that --check exits with zero right after a generate, exits with one after a filter file is edited, and leaves the
    /// edited file as it was.
    /// </summary>
    /// <param name="repositoryName">The fixture to run against.</param>
    public static void CheckExitsZeroWhenCurrentAndOneAfterAnEdit(string repositoryName)
    {
        using var scenario = RepositoryScenario.Open(repositoryName);
        scenario.GenerateJson();
        CliRun current = scenario.RunWithConfig("generate", "--check", "--no-animation");
        string editedPath = Path.Combine(scenario.Filters.FullPath, "one-with-deps.slnf");
        const string editedContent = "{}\n";
        File.WriteAllText(editedPath, editedContent);

        CliRun drifted = scenario.RunWithConfig("generate", "--check", "--no-animation");

        current.ExitCode.ShouldBe(ToolExitCodes.Success);
        drifted.ExitCode.ShouldBe(ToolExitCodes.Drift);
        File.ReadAllText(editedPath).ShouldBe(editedContent, "check must not write the file");
    }

    /// <summary>
    /// Checks that doctor exits with the code recorded for the fixture on its pinned commit, prints one JSON document, and
    /// that the exit code agrees with the document.
    /// </summary>
    /// <param name="repositoryName">The fixture to run against.</param>
    public static void DoctorExitsWithTheRecordedCodeAndPrintsOneJsonDocument(string repositoryName)
    {
        using var scenario = RepositoryScenario.Open(repositoryName);
        scenario.GenerateJson();

        CliRun doctor = scenario.RunWithConfig("doctor", "--format", "json", "--no-animation");

        doctor.ExitCode.ShouldBe(scenario.Pin.RequireExpectations().DoctorExitCode, "the exit code recorded in fixtures.json");
        DoctorReport report = JsonReport.Read<DoctorReport>(doctor.StandardOutput);
        (doctor.ExitCode == ToolExitCodes.DoctorErrors).ShouldBe(report.HasErrors);
    }
}
