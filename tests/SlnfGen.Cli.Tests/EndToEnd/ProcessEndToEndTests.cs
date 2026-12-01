using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Runs the built slnfgen assembly as a separate process, so that the real Main, its console streams and its exit codes are
/// exercised together: a version query, a generate run with the exact filter files it writes, a check after a change, and a
/// command line with an unknown option.
/// </summary>
public sealed class ProcessEndToEndTests : IDisposable
{
    private const string WithDependenciesFilter = "with-deps";
    private const string NoTestsFilter = "no-tests";

    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Writes a five-project solution, where A references B, B references C, D is unrelated, and the test project references A.
    /// Also writes the configuration with two filters: one that follows A's dependencies, and one that excludes the tests.
    /// </summary>
    public ProcessEndToEndTests()
    {
        repository = new SampleRepositoryBuilder(folder)
            .WriteXmlSolution(
                "App.slnx",
                "src/A/A.csproj",
                "src/B/B.csproj",
                "src/C/C.csproj",
                "src/D/D.csproj",
                "src/Tests/App.Tests/App.Tests.csproj")
            .WriteProject("src/A/A.csproj", "..\\B\\B.csproj")
            .WriteProject("src/B/B.csproj", "..\\C\\C.csproj")
            .WriteProject("src/C/C.csproj")
            .WriteProject("src/D/D.csproj")
            .WriteProject("src/Tests/App.Tests/App.Tests.csproj", "..\\..\\A\\A.csproj");
        WriteConfig(includedProject: "A");
    }

    /// <summary>
    /// Removes the sample.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public async Task Version_PrintsTheVersionAndExitsWithSuccess()
    {
        ProcessOutcome outcome = await SlnfGenProcess.RunAsync(folder.FullPath, "--version");

        outcome.ExitCode.ShouldBe(0);
        Version.TryParse(outcome.StandardOutput.Trim(), out _).ShouldBeTrue(outcome.StandardOutput);
    }

    [Fact]
    public async Task Generate_WritesTheExactFiltersAndExitsWithSuccess()
    {
        ProcessOutcome outcome = await GenerateAsync();

        outcome.ExitCode.ShouldBe(0);
        repository.ReadText(WithDependenciesFilter + ".slnf").ShouldBe(
            """
            {
              "solution": {
                "path": "App.slnx",
                "projects": [
                  "src\\A\\A.csproj",
                  "src\\B\\B.csproj",
                  "src\\C\\C.csproj"
                ]
              }
            }

            """);
        repository.ReadText(NoTestsFilter + ".slnf").ShouldBe(
            """
            {
              "solution": {
                "path": "App.slnx",
                "projects": [
                  "src\\A\\A.csproj",
                  "src\\B\\B.csproj",
                  "src\\C\\C.csproj",
                  "src\\D\\D.csproj"
                ]
              }
            }

            """);
    }

    [Fact]
    public async Task GenerateCheck_AfterTheConfigChanges_ExitsWithDriftAndWritesNothing()
    {
        await GenerateAsync();
        string before = repository.ReadText(WithDependenciesFilter + ".slnf");
        WriteConfig(includedProject: "D");

        ProcessOutcome outcome = await SlnfGenProcess.RunAsync(
            folder.FullPath,
            "generate",
            repository.ConfigPath,
            "--check");

        outcome.ExitCode.ShouldBe(1);
        outcome.StandardOutput.ShouldContain("Drift:");
        repository.ReadText(WithDependenciesFilter + ".slnf").ShouldBe(before);
    }

    [Fact]
    public async Task UnknownOption_ExitsWithUsageErrorAndNamesTheOption()
    {
        ProcessOutcome outcome = await SlnfGenProcess.RunAsync(folder.FullPath, "generate", "--no-such-option");

        outcome.ExitCode.ShouldBe(2);
        (outcome.StandardOutput + outcome.StandardError).ShouldContain("no-such-option");
    }

    private Task<ProcessOutcome> GenerateAsync()
    {
        return SlnfGenProcess.RunAsync(folder.FullPath, "generate", repository.ConfigPath);
    }

    private void WriteConfig(string includedProject)
    {
        repository.WriteConfig($$"""
            {
              "solution": "App.slnx",
              "filters": [
                { "name": "with-deps", "include": [ { "project": "{{includedProject}}", "withDependencies": true } ] },
                { "name": "no-tests", "exclude": [ { "project": "**/*Tests*", "withDependencies": false } ] }
              ]
            }
            """);
    }
}
