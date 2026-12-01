using Shouldly;
using SlnfGen.Cli.Host;
using SlnfGen.Cli.Progress;
using SlnfGen.Cli.Tests.Support;
using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Progress;

/// <summary>
/// Checks the progress session: an interactive ANSI console shows the phases on a live display, and any other console runs the
/// work with no progress control characters in its output.
/// </summary>
public sealed class ProgressSessionTests
{
    private static readonly ProgressOptions AnimatedOptions = new(
        NoAnimationFlag: false,
        JsonOutput: false,
        Quiet: false,
        Verbose: false);

    [Fact]
    public void AnimatedSession_ShowsEachPhaseTheWorkReports()
    {
        using TestConsole console = new();
        console.Interactive();
        console.EmitAnsiSequences();
        var reporter = new SwitchableProgressReporter();
        var session = new ProgressSession(console, new ConsoleCapabilities(console, new FakeCliEnvironment()), reporter);

        session.Run(AnimatedOptions, "Loading the configuration", () => ReportPhase(reporter, "Reading projects", steps: 3));

        console.Output.ShouldContain("Reading projects");
    }

    [Fact]
    public void AnimatedSession_EmitsControlSequencesForItsFrames()
    {
        using TestConsole console = new();
        console.Interactive();
        console.EmitAnsiSequences();
        var reporter = new SwitchableProgressReporter();
        var session = new ProgressSession(console, new ConsoleCapabilities(console, new FakeCliEnvironment()), reporter);

        session.Run(AnimatedOptions, "Loading", () => ReportPhase(reporter, "Writing filters", steps: 2));

        console.Output.ShouldContain("\u001b[");
    }

    [Fact]
    public void PlainSession_WithNonInteractiveConsole_PrintsNoControlCharacters()
    {
        using TestConsole console = new();
        var reporter = new SwitchableProgressReporter();
        var session = new ProgressSession(console, new ConsoleCapabilities(console, new FakeCliEnvironment()), reporter);

        session.Run(AnimatedOptions, "Loading", () => ReportPhase(reporter, "Reading projects", steps: 2));

        console.Output.ShouldNotContain("\u001b");
        console.Output.ShouldBeEmpty();
    }

    [Fact]
    public void PlainSession_WithVerbose_PrintsThePhaseLines()
    {
        using TestConsole console = new();
        var reporter = new SwitchableProgressReporter();
        var session = new ProgressSession(console, new ConsoleCapabilities(console, new FakeCliEnvironment()), reporter);
        ProgressOptions verbose = new(NoAnimationFlag: false, JsonOutput: false, Quiet: false, Verbose: true);

        session.Run(verbose, "Loading", () => ReportPhase(reporter, "Reading projects", steps: 2));

        console.Output.ShouldContain("Reading projects: 2/2");
    }

    [Fact]
    public void Session_ReturnsWhatTheWorkReturned()
    {
        using TestConsole console = new();
        var reporter = new SwitchableProgressReporter();
        var session = new ProgressSession(console, new ConsoleCapabilities(console, new FakeCliEnvironment()), reporter);

        int result = session.Run(AnimatedOptions, "Loading", () => 42);

        result.ShouldBe(42);
    }

    private static int ReportPhase(SwitchableProgressReporter reporter, string phase, int steps)
    {
        reporter.Start(phase, steps);
        for (int step = 0; step < steps; step++)
        {
            reporter.Advance();
        }

        reporter.Complete();
        return steps;
    }
}
