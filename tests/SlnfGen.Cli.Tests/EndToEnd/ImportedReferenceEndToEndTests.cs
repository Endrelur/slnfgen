using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks what a user sees when a project reference is declared in Directory.Build.targets. With followImports set to false
/// (the 0.1.x behaviour) generate reports GEN005 as a warning that names the file and the line and does not follow the
/// reference. With the default, the reference is followed and GEN005 is not reported.
/// </summary>
public sealed class ImportedReferenceEndToEndTests : IDisposable
{
    private const string FindingId = "GEN005";

    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Writes a two-project sample whose root Directory.Build.targets references project B on line 3.
    /// </summary>
    public ImportedReferenceEndToEndTests()
    {
        repository = new SampleRepositoryBuilder(folder)
            .WriteXmlSolution("App.slnx", "src/A/A.csproj", "src/B/B.csproj")
            .WriteProject("src/A/A.csproj")
            .WriteProject("src/B/B.csproj");
        folder.WriteText("Directory.Build.targets", """
            <Project>
              <ItemGroup>
                <ProjectReference Include="src\B\B.csproj" />
              </ItemGroup>
            </Project>
            """);
        repository.WriteConfig("""
            { "solution": "App.slnx", "followImports": false, "filters": [ { "name": "all" } ] }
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
    public void JsonOutput_ReferenceInDirectoryBuildTargets_ReportsGen005WarningWithTheFileAndLine()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", repository.ConfigPath, "--format", "json", "--no-animation");

        result.ExitCode.ShouldBe(0);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        JsonElement finding = document.RootElement.GetProperty("findings").EnumerateArray()
            .Single(candidate => string.Equals(candidate.GetProperty("id").GetString(), FindingId, StringComparison.Ordinal));
        finding.GetProperty("severity").GetString().ShouldBe("warning");
        string message = finding.GetProperty("message").GetString() ?? string.Empty;
        message.ShouldContain("Directory.Build.targets");
        message.ShouldContain("line 3");
    }

    [Fact]
    public void Generate_DefaultConfig_FollowsTheReferenceAndReportsNoGen005()
    {
        folder.WriteText("Directory.Build.targets", """
            <Project>
              <ItemGroup Condition="'$(MSBuildProjectName)' == 'A'">
                <ProjectReference Include="..\\B\\B.csproj" />
              </ItemGroup>
            </Project>
            """);
        repository.WriteConfig("""
            { "solution": "App.slnx", "filters": [ { "name": "a-closure", "include": [ { "project": "A", "withDependencies": true } ] } ] }
            """);
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", repository.ConfigPath, "--format", "json", "--no-animation");

        result.ExitCode.ShouldBe(0);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        document.RootElement.GetProperty("findings").EnumerateArray()
            .Select(candidate => candidate.GetProperty("id").GetString())
            .ShouldNotContain(FindingId, StringComparer.Ordinal);
        repository.ReadText("a-closure.slnf").ShouldContain("src\\\\B\\\\B.csproj");
    }

    [Fact]
    public void TextOutput_ReferenceInDirectoryBuildTargets_ShowsTheWarningWithoutVerbose()
    {
        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath, "--no-animation");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("Directory.Build.targets");
    }
}
