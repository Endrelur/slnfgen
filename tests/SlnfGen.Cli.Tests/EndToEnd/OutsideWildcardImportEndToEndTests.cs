using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks that a wildcard import that matches files outside the solution folder does not list their names (security review F4):
/// a hostile project that imports <c>/home/*/.ssh/*</c> would otherwise publish a listing of that folder in its report. The
/// finding gives the pattern and the count of matched files only; a file inside the solution keeps its name.
/// </summary>
public sealed class OutsideWildcardImportEndToEndTests : IDisposable
{
    private readonly TempDirectory folder = new();
    private readonly TempDirectory outside = new();
    private readonly string configPath;

    /// <summary>
    /// Writes a solution whose project imports every file of a folder outside it, and one unreadable file inside it.
    /// </summary>
    public OutsideWildcardImportEndToEndTests()
    {
        outside.WriteText(".ssh/id_secret_key", "-----BEGIN KEY-----");
        outside.WriteText(".ssh/known_secret_hosts", "host ssh-ed25519 AAAA");
        folder.WriteText("build/inside_broken.props", "not xml");
        new SampleRepositoryBuilder(folder).WriteXmlSolution("App.slnx", "src/A/A.csproj");
        string pattern = outside.FullPath.Replace('\\', '/') + "/*/*";
        folder.WriteText(
            "src/A/A.csproj",
            $$"""
            <Project Sdk="Microsoft.NET.Sdk">
              <Import Project="{{pattern}}" />
              <Import Project="../../build/*.props" />
            </Project>
            """);
        configPath = folder.WriteText(
            "slnfgen.json",
            """
            {
              "solution": "App.slnx",
              "filters": [ { "name": "a", "include": [ { "project": "A" } ] } ]
            }
            """);
    }

    /// <summary>
    /// Removes the sample and the outside folder.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
        outside.Dispose();
    }

    [Fact]
    public void Generate_Json_GivesThePatternAndTheCount_AndNoOutsideName()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", configPath, "--format", "json", "--no-animation");

        result.ExitCode.ShouldBe(0);
        string json = host.RawOutput.Text;
        json.ShouldNotContain("id_secret_key");
        json.ShouldNotContain("known_secret_hosts");
        json.ShouldContain("inside_broken.props");
        using var document = JsonDocument.Parse(json);
        List<string> messages = [.. document.RootElement.GetProperty("findings").EnumerateArray().Select(finding => finding.GetProperty("message").GetString()!)];
        messages.ShouldContain(message => message.Contains("matches 2 files outside the solution folder", StringComparison.Ordinal));
    }

    [Fact]
    public void Generate_Text_GivesNoOutsideName()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", configPath, "-v", "--no-animation");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldNotContain("id_secret_key");
        result.Output.ShouldNotContain("known_secret_hosts");
        result.Output.ShouldContain("matches 2 files outside the solution folder");
    }
}
