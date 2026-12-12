using Shouldly;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Rendering.Generate;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Cli.Timing;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Rendering;

/// <summary>
/// Checks that a filter output path and a project path from a file system, with a line feed or a carriage return in them, print as
/// visible escapes in the generate report and never start a line of their own.
/// </summary>
public sealed class GenerateEscapeSinkTests
{
    private static readonly RenderOptions Plain = new(Verbose: false, Quiet: false, ShowDiff: false, CheckOnly: false);
    private static readonly RenderOptions WithDiff = Plain with
    {
        ShowDiff = true
    };

    [Fact]
    public void FilterTable_OutputPathWithNewlineAndCarriageReturn_PrintsVisibleEscapesAndStartsNoLine()
    {
        using TestConsole console = new();
        GenerationReport report = ReportFixtures.Single(ReportFixtures.Outcome(
            "backend",
            FilterChangeKind.New,
            written: null,
            outputPath: "out\nINJECTED\rCARRIAGE.slnf"));

        Render(console, report, Plain);

        console.Output.ShouldContain("out\\nINJECTED\\rCARRIAGE.slnf");
        console.Output.ShouldNotStartALine("INJECTED");
        console.Output.ShouldNotStartALine("CARRIAGE");
    }

    [Fact]
    public void ProjectChange_ProjectPathWithNewlineAndCarriageReturn_PrintsVisibleEscapesAndStartsNoLine()
    {
        using TestConsole console = new();
        GenerationReport report = ReportFixtures.Single(ReportFixtures.Outcome(
            "backend",
            FilterChangeKind.Changed,
            WriteOutcome.Written,
            added: ["src/A\nINJECTED\rCARRIAGE/A.csproj"]));

        Render(console, report, WithDiff);

        console.Output.ShouldContain("+ src/A\\nINJECTED\\rCARRIAGE/A.csproj");
        console.Output.ShouldNotStartALine("INJECTED");
        console.Output.ShouldNotStartALine("CARRIAGE");
    }

    private static void Render(TestConsole console, GenerationReport report, RenderOptions options)
    {
        new TextGenerateReportRenderer(console, new RunTimings()).Render(report, options);
    }
}
