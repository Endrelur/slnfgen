using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using Spectre.Console.Testing;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Runs the real program over a small sample solution in a temporary folder: real adapters, real use cases, and real files.
/// </summary>
public sealed class GenerateEndToEndTests : IDisposable
{
    private const string AllAppsExpected = """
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

        """;

    private const string JustBExpected = """
        {
          "solution": {
            "path": "App.slnx",
            "projects": [
              "src\\B\\B.csproj"
            ]
          }
        }

        """;

    private readonly TempDirectory folder = new();

    public GenerateEndToEndTests()
    {
        WriteSampleSolution();
        WriteConfig(justBIncludes: "B");
    }

    /// <summary>
    /// Removes the sample solution.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void Generate_WritesEachFilterWithTheExactContent()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", ConfigPath);

        result.ExitCode.ShouldBe(0);
        File.ReadAllText(Path.Combine(folder.FullPath, "all-apps.slnf")).ShouldBe(AllAppsExpected);
        File.ReadAllText(Path.Combine(folder.FullPath, "just-b.slnf")).ShouldBe(JustBExpected);
        result.Output.ShouldContain("New, written");
    }

    [Fact]
    public void Check_AfterAWrite_ExitsWithZero()
    {
        var host = CliTestHost.WithRealUseCases();
        host.Run("generate", ConfigPath);

        CliRunResult result = host.Run("generate", ConfigPath, "--check");

        result.ExitCode.ShouldBe(0);
    }

    [Fact]
    public void Check_WithMissingFilterFiles_ExitsWithOneAndWritesNothing()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", ConfigPath, "--check");

        result.ExitCode.ShouldBe(1);
        File.Exists(Path.Combine(folder.FullPath, "all-apps.slnf")).ShouldBeFalse();
        File.Exists(Path.Combine(folder.FullPath, "just-b.slnf")).ShouldBeFalse();
    }

    [Fact]
    public void Check_WhenTheConfigChanges_ExitsWithOneAndWritesNothing()
    {
        var host = CliTestHost.WithRealUseCases();
        host.Run("generate", ConfigPath);
        WriteConfig(justBIncludes: "C");

        CliRunResult result = host.Run("generate", ConfigPath, "--check");

        result.ExitCode.ShouldBe(1);
        File.ReadAllText(Path.Combine(folder.FullPath, "just-b.slnf")).ShouldBe(JustBExpected);
        result.Output.ShouldContain("Drift:");
    }

    [Fact]
    public void Diff_WithDryRun_ShowsTheChangeAndWritesNothing()
    {
        var host = CliTestHost.WithRealUseCases();
        host.Run("generate", ConfigPath);
        WriteConfig(justBIncludes: "C");

        CliRunResult result = host.Run("generate", ConfigPath, "--diff", "--dry-run");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("+ src/C/C.csproj");
        result.Output.ShouldContain("- src/B/B.csproj");
        File.ReadAllText(Path.Combine(folder.FullPath, "just-b.slnf")).ShouldBe(JustBExpected);
    }

    [Fact]
    public void DryRun_OnAFreshFolder_CreatesNoFile()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", ConfigPath, "--dry-run");

        result.ExitCode.ShouldBe(0);
        File.Exists(Path.Combine(folder.FullPath, "all-apps.slnf")).ShouldBeFalse();
    }

    [Fact]
    public void Doctor_OnAHealthyConfig_ExitsWithZero()
    {
        var host = CliTestHost.WithRealUseCases();
        host.Run("generate", ConfigPath);

        CliRunResult result = host.Run("doctor", ConfigPath);

        result.ExitCode.ShouldBe(0);
    }

    [Fact]
    public void Doctor_WithJson_WritesOneDocumentWithNoErrors()
    {
        CliTestHost.WithRealUseCases().Run("generate", ConfigPath);
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("doctor", ConfigPath, "--format", "json");

        result.ExitCode.ShouldBe(0);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        document.RootElement.GetProperty("hasErrors").GetBoolean().ShouldBeFalse();
        result.Output.ShouldBeEmpty();
    }

    [Fact]
    public void Generate_WithJson_WritesOneDocumentAndNoConsoleText()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", ConfigPath, "--format", "json");

        result.ExitCode.ShouldBe(0);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        document.RootElement.GetProperty("filters").GetArrayLength().ShouldBe(2);
        result.Output.ShouldBeEmpty();
    }

    [Fact]
    public void Generate_WithAnInteractiveAnsiConsole_ShowsThePhasesOnALiveDisplay()
    {
        var host = CliTestHost.WithRealUseCases();
        host.Console.Interactive().EmitAnsiSequences();

        CliRunResult result = host.Run("generate", ConfigPath);

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("Reading projects");
        result.Output.ShouldContain("\u001b[");
    }

    private string ConfigPath => Path.Combine(folder.FullPath, "slnfgen.json");

    private void WriteSampleSolution()
    {
        folder.WriteText("App.slnx", """
            <Solution>
              <Project Path="src/A/A.csproj" />
              <Project Path="src/B/B.csproj" />
              <Project Path="src/C/C.csproj" />
            </Solution>
            """);
        folder.WriteText("src/A/A.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="..\B\B.csproj" />
              </ItemGroup>
            </Project>
            """);
        folder.WriteText("src/B/B.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="..\C\C.csproj" />
              </ItemGroup>
            </Project>
            """);
        folder.WriteText("src/C/C.csproj", """
            <Project Sdk="Microsoft.NET.Sdk" />
            """);
    }

    private void WriteConfig(string justBIncludes)
    {
        folder.WriteText("slnfgen.json", $$"""
            {
              "solution": "App.slnx",
              "filters": [
                { "name": "all-apps", "include": [ { "project": "A", "withDependencies": true } ] },
                { "name": "just-b", "include": [ { "project": "{{justBIncludes}}", "withDependencies": false } ] }
              ]
            }
            """);
    }
}
