using Shouldly;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Rendering.Doctor;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Cli.Timing;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;
using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Rendering;

/// <summary>
/// Checks the text report of a doctor run: one labelled line per finding, a summary, and what quiet output keeps.
/// </summary>
public sealed class TextDoctorReportRendererTests
{
    private static readonly RenderOptions Plain = new(Verbose: false, Quiet: false, ShowDiff: false, CheckOnly: false);

    [Fact]
    public void EachFinding_HasItsLabelAndIdentifier()
    {
        using TestConsole console = new();
        var report = new DoctorReport(
            [
                new Finding("ENV001", Severity.Info, ".NET runtime found.", Hint: null),
                ReportFixtures.FindingWithHint("CFG002", Severity.Warning, "A pattern matches nothing."),
                ReportFixtures.FindingWithHint("SOL001", Severity.Error, "The solution is missing."),
            ]);

        new TextDoctorReportRenderer(console, new RunTimings()).Render(report, Plain);

        console.Output.ShouldContain("OK");
        console.Output.ShouldContain("WARN");
        console.Output.ShouldContain("ERROR");
        console.Output.ShouldContain("CFG002 A pattern matches nothing.");
        console.Output.ShouldContain("Summary: 1 ok, 1 warning(s), 1 error(s).");
    }

    [Fact]
    public void Quiet_WithoutErrors_KeepsWarningsAndDropsTheSummary()
    {
        using TestConsole console = new();
        var report = new DoctorReport(
            [
                new Finding("ENV001", Severity.Info, ".NET runtime found.", Hint: null),
                ReportFixtures.FindingWithHint("CFG002", Severity.Warning, "A pattern matches nothing."),
            ]);

        new TextDoctorReportRenderer(console, new RunTimings()).Render(report, Plain with
        {
            Quiet = true
        });

        console.Output.ShouldNotContain(".NET runtime found.");
        console.Output.ShouldContain("CFG002");
        console.Output.ShouldNotContain("Summary:");
    }

    [Fact]
    public void Quiet_WithErrors_KeepsTheLineThatSaysThereAreErrors()
    {
        using TestConsole console = new();
        var report = new DoctorReport([ReportFixtures.FindingWithHint("SOL001", Severity.Error, "The solution is missing.")]);

        new TextDoctorReportRenderer(console, new RunTimings()).Render(report, Plain with
        {
            Quiet = true
        });

        console.Output.ShouldContain("Summary: 0 ok, 0 warning(s), 1 error(s).");
    }
}
