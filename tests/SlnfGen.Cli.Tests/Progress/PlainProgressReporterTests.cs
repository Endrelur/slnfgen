using Shouldly;
using SlnfGen.Cli.Progress;
using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Progress;

/// <summary>
/// Checks that plain progress prints phase lines only in verbose output, and that the step count is exact under parallel use.
/// </summary>
public sealed class PlainProgressReporterTests
{
    [Fact]
    public void WithoutVerbose_PrintsNothing()
    {
        using TestConsole console = new();
        var reporter = new PlainProgressReporter(console, verbose: false);

        reporter.Start("Reading projects", 3);
        reporter.Advance();
        reporter.Complete();

        console.Output.ShouldBeEmpty();
    }

    [Fact]
    public void WithVerbose_PrintsTheStartAndTheFinishedCount()
    {
        using TestConsole console = new();
        var reporter = new PlainProgressReporter(console, verbose: true);

        reporter.Start("Reading projects", 3);
        reporter.Advance();
        reporter.Advance();
        reporter.Advance();
        reporter.Complete();

        console.Output.ShouldContain("Reading projects: 0/3");
        console.Output.ShouldContain("Reading projects: 3/3");
    }

    [Fact]
    public void WithVerbose_CountsStepsReportedFromParallelWorkers()
    {
        using TestConsole console = new();
        var reporter = new PlainProgressReporter(console, verbose: true);
        reporter.Start("Reading projects", 5000);

        Parallel.For(0, 5000, _ => reporter.Advance());
        reporter.Complete();

        console.Output.ShouldContain("Reading projects: 5000/5000");
    }

    [Fact]
    public void WithVerbose_EscapesTheMarkupOfThePhaseName()
    {
        using TestConsole console = new();
        var reporter = new PlainProgressReporter(console, verbose: true);

        reporter.Start("[Core] phase", 1);

        console.Output.ShouldContain("[Core] phase: 0/1");
    }
}
