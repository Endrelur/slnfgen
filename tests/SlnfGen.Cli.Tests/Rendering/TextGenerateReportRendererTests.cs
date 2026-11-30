using Shouldly;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Rendering.Generate;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Cli.Timing;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Rendering;

/// <summary>
/// Checks the text report of a generate run: the table, the project changes, the findings, the check line and the timings.
/// </summary>
public sealed class TextGenerateReportRendererTests
{
    private static readonly RenderOptions Plain = new(Verbose: false, Quiet: false, ShowDiff: false, CheckOnly: false);

    [Fact]
    public void Table_ListsEachFilterWithItsStatus()
    {
        using TestConsole console = new();
        var report = new GenerationReport(
            Filters:
            [
                ReportFixtures.Outcome("backend", FilterChangeKind.New, WriteOutcome.Written),
                ReportFixtures.Outcome("frontend", FilterChangeKind.Changed, written: null),
                ReportFixtures.Outcome("shared", FilterChangeKind.Unchanged, WriteOutcome.Unchanged),
            ],
            Findings: [],
            HasDrift: true);

        Render(console, report, Plain);

        console.Output.ShouldContain("backend");
        console.Output.ShouldContain("New, written");
        console.Output.ShouldContain("frontend");
        console.Output.ShouldContain("Changed, would write");
        console.Output.ShouldContain("Unchanged");
    }

    [Fact]
    public void Diff_ShowsAddedAndRemovedProjectsWithSigns()
    {
        using TestConsole console = new();
        GenerationReport report = Single(ReportFixtures.Outcome(
            "backend",
            FilterChangeKind.Changed,
            WriteOutcome.Written,
            added: ["src/Api/Api.csproj"],
            removed: ["src/Old/Old.csproj"]));

        Render(console, report, Plain with
        {
            ShowDiff = true
        });

        console.Output.ShouldContain("+ src/Api/Api.csproj");
        console.Output.ShouldContain("- src/Old/Old.csproj");
    }

    [Fact]
    public void Diff_SaysANewFileIsNew()
    {
        using TestConsole console = new();
        GenerationReport report = Single(ReportFixtures.Outcome("backend", FilterChangeKind.New, written: null));

        Render(console, report, Plain with
        {
            ShowDiff = true
        });

        console.Output.ShouldContain("new file");
    }

    [Fact]
    public void Findings_ShowTheIdentifierFirstAndTheHint()
    {
        using TestConsole console = new();
        var report = new GenerationReport(
            Filters: [],
            Findings: [ReportFixtures.FindingWithHint("GEN001", Severity.Warning, "Project A references B.")],
            HasDrift: false);

        Render(console, report, Plain);

        console.Output.ShouldContain("GEN001 warning: Project A references B.");
        console.Output.ShouldContain("Hint: Fix it.");
    }

    [Fact]
    public void Quiet_HidesTheTableAndInformationalFindingsButKeepsWarnings()
    {
        using TestConsole console = new();
        var report = new GenerationReport(
            Filters: [ReportFixtures.Outcome("backend", FilterChangeKind.New, WriteOutcome.Written)],
            Findings:
            [
                ReportFixtures.FindingWithHint("ENV001", Severity.Info, "Runtime found."),
                ReportFixtures.FindingWithHint("GEN001", Severity.Warning, "Reference outside the solution."),
            ],
            HasDrift: false);

        Render(console, report, Plain with
        {
            Quiet = true
        });

        console.Output.ShouldNotContain("backend");
        console.Output.ShouldNotContain("Runtime found.");
        console.Output.ShouldContain("GEN001 warning");
    }

    [Fact]
    public void CheckWithDrift_ExplainsTheDriftLine()
    {
        using TestConsole console = new();
        GenerationReport report = Single(ReportFixtures.Outcome("backend", FilterChangeKind.Changed, written: null));

        Render(console, report, Plain with
        {
            CheckOnly = true,
            Quiet = true
        });

        console.Output.ShouldContain("Drift:");
        console.Output.ShouldContain("1 filter differs");
    }

    [Fact]
    public void Verbose_ShowsTheElapsedTimeAndInformationalFindings()
    {
        using TestConsole console = new();
        var timings = new RunTimings();
        timings.Record(TimeSpan.FromMilliseconds(1500));
        var report = new GenerationReport(
            Filters: [],
            Findings: [ReportFixtures.FindingWithHint("ENV001", Severity.Info, "Runtime found.")],
            HasDrift: false);

        Render(console, report, Plain with
        {
            Verbose = true
        }, timings);

        console.Output.ShouldContain("Completed in 1.50 s");
        console.Output.ShouldContain("Runtime found.");
    }

    [Fact]
    public void Names_WithBrackets_AreShownLiterally()
    {
        using TestConsole console = new();
        GenerationReport report = Single(ReportFixtures.Outcome("[Core] filter", FilterChangeKind.New, WriteOutcome.Written));

        Render(console, report, Plain);

        console.Output.ShouldContain("[Core] filter");
    }

    [Fact]
    public void NonInteractiveOutput_ContainsNoControlCharacters()
    {
        using TestConsole console = new();
        GenerationReport report = Single(ReportFixtures.Outcome("backend", FilterChangeKind.Changed, WriteOutcome.Written, added: ["A/A.csproj"]));

        Render(console, report, Plain with
        {
            ShowDiff = true
        });

        console.Output.ShouldNotContain("\u001b");
    }

    private static GenerationReport Single(SlnfGen.Contracts.Generate.FilterOutcome outcome)
    {
        return new GenerationReport(Filters: [outcome], Findings: [], HasDrift: outcome.Diff.Kind != FilterChangeKind.Unchanged);
    }

    private static void Render(TestConsole console, GenerationReport report, RenderOptions options, RunTimings? timings = null)
    {
        var renderer = new TextGenerateReportRenderer(console, timings ?? new RunTimings());
        renderer.Render(report, options);
    }
}
