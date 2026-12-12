using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks how an import in a project file is reported. The file it names is not read, so the finding is information: the
/// text output hides it unless the run is verbose, and the JSON output always carries it with the info severity.
/// </summary>
public sealed class ImportFindingsEndToEndTests : IDisposable
{
    private const string FindingId = "GEN002";
    private const string ImportMessage = "imported file is not scanned for references";

    private readonly TempDirectory folder = new();
    private readonly SampleRepositoryBuilder repository;

    /// <summary>
    /// Writes a two-project sample in which A imports a shared props file instead of referencing B.
    /// </summary>
    public ImportFindingsEndToEndTests()
    {
        repository = new SampleRepositoryBuilder(folder)
            .WriteXmlSolution("App.slnx", "src/A/A.csproj", "src/B/B.csproj")
            .WriteProject("src/B/B.csproj");
        folder.WriteText(
            "src/A/A.csproj",
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <Import Project="..\Shared\shared.props" />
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
    public void JsonOutput_ImportedFile_ReportsGen002WithTheInfoSeverity()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", repository.ConfigPath, "--format", "json", "--no-animation");

        result.ExitCode.ShouldBe(0);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        JsonElement finding = document.RootElement.GetProperty("findings").EnumerateArray()
            .Single(candidate => string.Equals(candidate.GetProperty("id").GetString(), FindingId, StringComparison.Ordinal));
        finding.GetProperty("severity").GetString().ShouldBe("info");
        string message = finding.GetProperty("message").GetString() ?? string.Empty;
        message.ShouldContain(ImportMessage);
    }

    [Fact]
    public void TextOutput_ImportedFileWithoutVerbose_HidesTheFinding()
    {
        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath, "--no-animation");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldNotContain(ImportMessage);
    }

    [Fact]
    public void TextOutput_ImportedFileWithVerbose_ShowsTheFinding()
    {
        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", repository.ConfigPath, "--no-animation", "-v");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain(ImportMessage);
    }
}
