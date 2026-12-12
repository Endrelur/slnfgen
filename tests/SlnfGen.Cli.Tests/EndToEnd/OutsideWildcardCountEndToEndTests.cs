using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Text.Json.Nodes;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks the count and the single report of the files that a wildcard import matches outside the solution folder: the count
/// is of the outside files only, and the import is reported once, however many of its files cannot be read.
/// </summary>
public sealed class OutsideWildcardCountEndToEndTests : IDisposable
{
    private const string Solution = "App.slnx";
    private readonly TempDirectory root = new();
    private readonly string configPath;

    /// <summary>
    /// Writes a solution in <c>work</c> whose project imports <c>../../../*/*.props</c>. That pattern matches one file inside the
    /// solution and two files in the sibling folder <c>outside</c>; none of the three is a readable project.
    /// </summary>
    public OutsideWildcardCountEndToEndTests()
    {
        root.WriteText("work/inside.props", "not xml");
        root.WriteText("outside/one.props", "not xml");
        root.WriteText("outside/two.props", "not xml");
        root.WriteText($"work/{Solution}", "<Solution><Project Path=\"src/A/A.csproj\" /></Solution>");
        root.WriteText(
            "work/src/A/A.csproj",
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <Import Project="../../../*/*.props" />
            </Project>
            """);
        configPath = root.WriteText(
            "work/slnfgen.json",
            $$"""
            { "solution": "{{Solution}}", "filters": [ { "name": "a", "include": [ { "project": "A" } ] } ] }
            """);
    }

    /// <summary>
    /// Removes the folders that the test wrote.
    /// </summary>
    public void Dispose()
    {
        root.Dispose();
    }

    [Fact]
    public void Generate_MixedInsideAndOutsideMatches_CountsOnlyTheOutsideFiles()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", configPath, "--format", "json", "--no-animation");

        result.ExitCode.ShouldBe(0);
        List<string> messages = Messages(host.RawOutput.Text);
        messages.ShouldContain(message => message.Contains("matches 2 files outside", StringComparison.Ordinal));
        messages.Where(message => message.Contains("matches 3 files", StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Fact]
    public void Generate_TwoUnreadableOutsideMatches_ReportsTheImportOnce()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", configPath, "--format", "json", "--no-animation");

        result.ExitCode.ShouldBe(0);
        List<string> messages = Messages(host.RawOutput.Text);
        messages.Count(message => message.Contains("matches 2 files outside", StringComparison.Ordinal)).ShouldBe(1);
    }

    private static List<string> Messages(string json)
    {
        return [.. JsonNode.Parse(json)!["findings"]!.AsArray().Select(node => node!["message"]!.GetValue<string>())];
    }
}
