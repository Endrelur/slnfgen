using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Reaches the exit codes that the generate and doctor commands document, each through a real file on disk: success, drift,
/// a missing configuration, a pattern that matches nothing, and a project file that is not valid XML.
/// </summary>
public sealed class ExitCodeEndToEndTests : IDisposable
{
    private const int Success = 0;
    private const int Drift = 1;
    private const int ConfigError = 2;
    private const int DoctorErrors = 3;
    private const int InputError = 4;

    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Writes a healthy two-project solution and a configuration that includes A with its dependencies.
    /// </summary>
    public ExitCodeEndToEndTests()
    {
        repository = new SampleRepositoryBuilder(folder)
            .WriteXmlSolution("App.slnx", "src/A/A.csproj", "src/B/B.csproj")
            .WriteProject("src/A/A.csproj", "..\\B\\B.csproj")
            .WriteProject("src/B/B.csproj");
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
    public void Generate_OnAHealthySample_ExitsWithSuccess()
    {
        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath);

        result.ExitCode.ShouldBe(Success);
    }

    [Fact]
    public void Generate_CheckAfterTheConfigChanges_ExitsWithDrift()
    {
        CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath);
        WriteConfig(includedProject: "B");

        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath, "--check");

        result.ExitCode.ShouldBe(Drift);
    }

    [Fact]
    public void Generate_WithAMissingConfigFile_ExitsWithConfigError()
    {
        string missingConfig = Path.Combine(folder.FullPath, "missing.json");

        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", missingConfig);

        result.ExitCode.ShouldBe(ConfigError);
    }

    [Fact]
    public void Doctor_WithAPatternThatMatchesNothing_ExitsWithDoctorErrors()
    {
        WriteConfig(includedProject: "Nope*");

        CliRunResult result = CliTestHost.WithRealUseCases().Run("doctor", repository.ConfigPath);

        result.ExitCode.ShouldBe(DoctorErrors);
        result.Output.ShouldContain("Nope*");
    }

    [Fact]
    public void Generate_WithANullFilterEntry_ExitsWithConfigErrorAndTheJsonPath()
    {
        repository.WriteConfig("{ \"solution\": \"App.slnx\", \"filters\": [null] }");

        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath);

        result.ExitCode.ShouldBe(ConfigError);
        result.Output.ShouldContain("$.filters[0]");
    }

    [Fact]
    public void Generate_WithAFilterNameThatLeavesTheOutputFolder_ExitsWithConfigErrorAndWritesNothingOutside()
    {
        string siblingName = Guid.NewGuid().ToString("N");
        string outside = Path.GetFullPath(Path.Combine(folder.FullPath, "..", siblingName));
        repository.WriteConfig(
            $"{{ \"solution\": \"App.slnx\", \"filters\": [ {{ \"name\": \"../{siblingName}/victim\" }} ] }}");

        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath);

        result.ExitCode.ShouldBe(ConfigError);
        Directory.Exists(outside).ShouldBeFalse();
    }

    [Fact]
    public void Generate_WithAProjectThatIsNotValidXml_ExitsWithInputError()
    {
        folder.WriteText("src/B/B.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">");

        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath);

        result.ExitCode.ShouldBe(InputError);
        result.Output.ShouldContain("GEN003");
    }

    private void WriteConfig(string includedProject)
    {
        repository.WriteConfig($$"""
            {
              "solution": "App.slnx",
              "filters": [
                { "name": "subset", "include": [ { "project": "{{includedProject}}", "withDependencies": true } ] }
              ]
            }
            """);
    }
}
