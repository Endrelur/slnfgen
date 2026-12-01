using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks that a filter with its own solution is generated against that solution, and that its filter file names that solution,
/// while the filters without one keep using the top-level solution.
/// </summary>
public sealed class SolutionOverrideEndToEndTests : IDisposable
{
    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Writes two XML solutions: Main lists A and B, and Other lists C and D.
    /// </summary>
    public SolutionOverrideEndToEndTests()
    {
        repository = new SampleRepositoryBuilder(folder)
            .WriteXmlSolution("Main.slnx", "src/A/A.csproj", "src/B/B.csproj")
            .WriteXmlSolution("Other.slnx", "src/C/C.csproj", "src/D/D.csproj")
            .WriteProject("src/A/A.csproj", "..\\B\\B.csproj")
            .WriteProject("src/B/B.csproj")
            .WriteProject("src/C/C.csproj")
            .WriteProject("src/D/D.csproj");
        repository.WriteConfig("""
            {
              "solution": "Main.slnx",
              "filters": [
                { "name": "main", "include": [ { "project": "A", "withDependencies": true } ] },
                { "name": "other", "solution": "Other.slnx" }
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
    public void Generate_FilterWithItsOwnSolution_WritesTheFilterAgainstThatSolution()
    {
        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath);

        result.ExitCode.ShouldBe(0);
        repository.ReadText("other.slnf").ShouldBe(
            """
            {
              "solution": {
                "path": "Other.slnx",
                "projects": [
                  "src\\C\\C.csproj",
                  "src\\D\\D.csproj"
                ]
              }
            }

            """);
    }

    [Fact]
    public void Generate_FilterWithoutAnOwnSolution_KeepsTheTopLevelSolution()
    {
        CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath);

        repository.ReadText("main.slnf").ShouldBe(
            """
            {
              "solution": {
                "path": "Main.slnx",
                "projects": [
                  "src\\A\\A.csproj",
                  "src\\B\\B.csproj"
                ]
              }
            }

            """);
    }
}
