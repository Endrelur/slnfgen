using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks that a classic .sln solution, the format Visual Studio writes for older projects, produces the same kind of filter as
/// an XML solution, with the solution path and the project paths written as Visual Studio writes them.
/// </summary>
public sealed class ClassicSolutionEndToEndTests : IDisposable
{
    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Writes a classic solution with three projects, where A references B and B references C.
    /// </summary>
    public ClassicSolutionEndToEndTests()
    {
        repository = new SampleRepositoryBuilder(folder)
            .WriteClassicSolution("App.sln", "src/A/A.csproj", "src/B/B.csproj", "src/C/C.csproj")
            .WriteProject("src/A/A.csproj", "..\\B\\B.csproj")
            .WriteProject("src/B/B.csproj", "..\\C\\C.csproj")
            .WriteProject("src/C/C.csproj");
        repository.WriteConfig("""
            {
              "solution": "App.sln",
              "filters": [
                { "name": "a-closure", "include": [ { "project": "A", "withDependencies": true } ] },
                { "name": "everything", "include": [] }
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
    public void Generate_FromAClassicSolution_WritesTheClosureWithTheSolutionPath()
    {
        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath);

        result.ExitCode.ShouldBe(0);
        repository.ReadText("a-closure.slnf").ShouldBe(
            """
            {
              "solution": {
                "path": "App.sln",
                "projects": [
                  "src\\A\\A.csproj",
                  "src\\B\\B.csproj",
                  "src\\C\\C.csproj"
                ]
              }
            }

            """);
    }

    [Fact]
    public void Generate_FromAClassicSolution_ListsEveryProjectInTheEverythingFilter()
    {
        CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath);

        FilterFileJson.ProjectsOf(repository.ReadText("everything.slnf")).Length.ShouldBe(3);
    }
}
