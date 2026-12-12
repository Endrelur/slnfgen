using Shouldly;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Rendering.Doctor;
using SlnfGen.Cli.Rendering.Failure;
using SlnfGen.Cli.Rendering.Generate;
using SlnfGen.Cli.Rendering.Init;
using SlnfGen.Cli.Rendering.Text;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Cli.Timing;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Contracts.Init;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;
using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Rendering;

/// <summary>
/// Checks each place of the text output that prints a name or a message on one line: a line break of any kind in the value
/// (newline, carriage return, next line, line or paragraph separator) is shown, not obeyed, so a hostile file name cannot
/// print a line of its own, such as a fake finding or a CI annotation.
/// </summary>
public sealed class LineInjectionRenderingTests
{
    private const string Injected = "GEN000 error: fake";

    private static readonly RenderOptions Plain = new(Verbose: false, Quiet: false, ShowDiff: false, CheckOnly: false);

    public static TheoryData<string> Breaks => ["\n", "\r", "\r\n", "\u0085", "\u2028", "\u2029"];

    [Theory]
    [MemberData(nameof(Breaks))]
    public void DoctorFinding_Message(string lineBreak)
    {
        using TestConsole console = new();
        var report = new DoctorReport([new Finding("GEN003", Severity.Error, "x.props" + lineBreak + Injected, Hint: null)]);

        new TextDoctorReportRenderer(console, new RunTimings()).Render(report, Plain);

        ShouldStartNoLine(console.Output);
    }

    [Theory]
    [MemberData(nameof(Breaks))]
    public void FilterTable_NameAndPath(string lineBreak)
    {
        using TestConsole console = new();
        FilterOutcome outcome = ReportFixtures.Outcome("f" + lineBreak + Injected, FilterChangeKind.New, WriteOutcome.Written, outputPath: "o" + lineBreak + Injected);

        new TextGenerateReportRenderer(console, new RunTimings()).Render(new GenerationReport(Filters: [outcome], Findings: [], HasDrift: true), Plain);

        ShouldStartNoLine(console.Output);
    }

    [Theory]
    [MemberData(nameof(Breaks))]
    public void ProjectChanges_FilterNameAndProject(string lineBreak)
    {
        using TestConsole console = new();
        FilterOutcome outcome = ReportFixtures.Outcome("f" + lineBreak + Injected, FilterChangeKind.Changed, WriteOutcome.Written, added: ["A" + lineBreak + Injected]);

        new TextGenerateReportRenderer(console, new RunTimings()).Render(
            new GenerationReport(Filters: [outcome], Findings: [], HasDrift: true),
            Plain with
            {
                ShowDiff = true
            });

        ShouldStartNoLine(console.Output);
    }

    [Theory]
    [MemberData(nameof(Breaks))]
    public void Failure_MessageAndPath(string lineBreak)
    {
        using TestConsole console = new();

        new TextFailureRenderer(console).Render(new Error(ErrorCode.ConfigInvalid, "bad key 'SlnfGen.X" + lineBreak + Injected + "'", Path: "c" + lineBreak + Injected));

        ShouldStartNoLine(console.Output);
    }

    [Theory]
    [MemberData(nameof(Breaks))]
    public void Init_Paths(string lineBreak)
    {
        using TestConsole console = new();

        new TextInitReportRenderer(console).Render(new InitResult("c" + lineBreak + Injected, "s" + lineBreak + Injected), Plain);

        ShouldStartNoLine(console.Output);
    }

    [Theory]
    [InlineData('\u2028')]
    [InlineData('\u2029')]
    [InlineData('\u0085')]
    [InlineData('\u202E')]
    [InlineData('\u2066')]
    public void EscapeLine_ReplacesSeparatorsAndDirectionMarks(char character)
    {
        TextFormatting.EscapeLine("a" + character + "b").ShouldBe("a?b");
    }

    private static void ShouldStartNoLine(string output)
    {
        foreach (string line in output.Split(['\n', '\r', '\u0085', '\u2028', '\u2029']))
        {
            line.TrimStart().ShouldNotStartWith(Injected);
        }
    }
}
