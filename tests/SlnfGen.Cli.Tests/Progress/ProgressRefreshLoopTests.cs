using Shouldly;
using SlnfGen.Cli.Progress;
using SlnfGen.Cli.Tests.Support;
using Spectre.Console;
using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Progress;

/// <summary>
/// Checks that the progress redraw loop draws while the display is alive, and that it draws nothing after it is disposed.
/// </summary>
public sealed class ProgressRefreshLoopTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(10);
    private static readonly TimeSpan Wait = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan FirstRedrawLimit = TimeSpan.FromSeconds(10);

    [Fact]
    public void WhileAlive_RedrawsTheDisplayOnItsInterval()
    {
        using TestConsole inner = new();
        inner.Interactive();
        inner.EmitAnsiSequences();
        var console = new WriteCountingConsole(inner);
        bool drewAgain = false;

        console.Progress().AutoRefresh(enabled: false).Start(context =>
        {
            using var stopRequested = new ManualResetEventSlim(initialState: false);
            using var redraws = new ProgressRefreshLoop(context, Interval, stopRequested);
            int writesWhenStarted = console.Writes;

            // A loaded machine can start the redraw thread late, so the test waits for the first redraw, up to a long limit,
            // and does not rely on a fixed pause.
            drewAgain = SpinWait.SpinUntil(() => console.Writes > writesWhenStarted, FirstRedrawLimit);
        });

        drewAgain.ShouldBeTrue(customMessage: "The loop did not redraw the display while it was alive.");
    }

    [Fact]
    public void AfterDispose_NoRedrawHappens()
    {
        using TestConsole inner = new();
        inner.Interactive();
        inner.EmitAnsiSequences();
        var console = new WriteCountingConsole(inner);
        int writesWhenDisposed = 0;
        int writesAfterWaiting = 0;

        console.Progress().AutoRefresh(enabled: false).Start(context =>
        {
            using var stopRequested = new ManualResetEventSlim(initialState: false);
            var redraws = new ProgressRefreshLoop(context, Interval, stopRequested);
            Thread.Sleep(Wait);
            redraws.Dispose();
            writesWhenDisposed = console.Writes;
            Thread.Sleep(Wait);
            writesAfterWaiting = console.Writes;
        });

        writesAfterWaiting.ShouldBe(writesWhenDisposed);
    }
}
