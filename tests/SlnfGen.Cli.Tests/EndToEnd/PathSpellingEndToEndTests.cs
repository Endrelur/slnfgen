using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks that project references written with backslashes, with forward slashes, and with a different letter case all resolve
/// to the solution's projects, so that each project is listed once, in the solution's spelling, with no warning.
/// </summary>
public sealed class PathSpellingEndToEndTests : IDisposable
{
    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Writes a solution of three projects whose references mix separators and letter case.
    /// </summary>
    public PathSpellingEndToEndTests()
    {
        repository = new SampleRepositoryBuilder(folder)
            .WriteXmlSolution("App.slnx", "src/A/A.csproj", "src/B/B.csproj", "src/C/C.csproj")
            .WriteProject("src/A/A.csproj", "..\\b\\B.csproj", "../c/C.csproj")
            .WriteProject("src/B/B.csproj", "..\\C\\C.csproj")
            .WriteProject("src/C/C.csproj");
        repository.WriteConfig("""
            {
              "solution": "App.slnx",
              "filters": [
                { "name": "a-closure", "include": [ { "project": "A", "withDependencies": true } ] }
              ]
            }
            """);
    }

    /// <summary>
    /// Removes the sample.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void Generate_WithMixedSeparatorsAndCase_ListsEachProjectOnceInTheSolutionSpelling()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", repository.ConfigPath, "--format", "json");

        result.ExitCode.ShouldBe(0);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        document.RootElement.GetProperty("findings").GetArrayLength().ShouldBe(0);
        repository.ReadText("a-closure.slnf").ShouldBe(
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
    }
}
