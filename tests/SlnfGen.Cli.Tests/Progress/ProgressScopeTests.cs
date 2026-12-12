using Shouldly;
using SlnfGen.Cli.Host;
using SlnfGen.Cli.Progress;
using SlnfGen.Cli.Tests.Support;
using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Progress;

/// <summary>
/// Checks that a progress display stops drawing before the call that shows it returns, whether the work completes, fails
/// or is cancelled. A display that keeps drawing after its call returns writes to a console the caller may have disposed.
/// </summary>
public sealed class ProgressScopeTests
{
    private const int ScopesPerCase = 200;

    // Three refresh intervals. A display that is still drawing writes again within this time.
    private static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(350);

    private static readonly ProgressOptions AnimatedOptions = new(
        NoAnimationFlag: false,
        JsonOutput: false,
        Quiet: false,
        Verbose: false);

    [Fact]
    public void CompletedScope_WritesNothingAfterItReturns()
    {
        AssertNoWritesAfterScopesReturn(session => session.Run(AnimatedOptions, "Loading", () => 1));
    }

    [Fact]
    public void FailedScope_WritesNothingAfterTheWorkThrows()
    {
        AssertNoWritesAfterScopesReturn(session => Should.Throw<InvalidOperationException>(
            () => session.Run(AnimatedOptions, "Loading", FailWithInvalidOperation)));
    }

    [Fact]
    public void CancelledScope_WritesNothingAfterTheCancellationReturns()
    {
        AssertNoWritesAfterScopesReturn(session => Should.Throw<OperationCanceledException>(
            () => session.Run(AnimatedOptions, "Loading", CancelTheWork)));
    }

    private static int FailWithInvalidOperation()
    {
        throw new InvalidOperationException("The work failed.");
    }

    private static int CancelTheWork()
    {
        throw new OperationCanceledException("The work was cancelled.");
    }

    // One console serves every scope, so a display left running from any scope shows up as a write after the last scope.
    private static void AssertNoWritesAfterScopesReturn(Action<ProgressSession> runScope)
    {
        using TestConsole inner = new();
        inner.Interactive();
        inner.EmitAnsiSequences();
        var console = new WriteCountingConsole(inner);
        var reporter = new SwitchableProgressReporter();
        var session = new ProgressSession(console, new ConsoleCapabilities(console, new FakeCliEnvironment()), reporter);

        for (int scope = 0; scope < ScopesPerCase; scope++)
        {
            runScope(session);
        }

        // The display must really have drawn, or the check below would pass for a display that never draws.
        console.Writes.ShouldBeGreaterThan(0);
        int writesWhenTheLastScopeReturned = console.Writes;
        Thread.Sleep(SettleTime);

        console.Writes.ShouldBe(
            writesWhenTheLastScopeReturned,
            customMessage: "A progress display kept drawing after its call returned.");
    }
}
