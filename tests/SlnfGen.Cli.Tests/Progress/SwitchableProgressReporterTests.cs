using NSubstitute;
using Shouldly;
using SlnfGen.Cli.Progress;
using SlnfGen.Contracts.Progress;
using Xunit;

namespace SlnfGen.Cli.Tests.Progress;

/// <summary>
/// Checks that the progress reporter that use cases receive forwards to the attached display only, and that worker threads can
/// report at the same time.
/// </summary>
public sealed class SwitchableProgressReporterTests
{
    [Fact]
    public void WithNothingAttached_ReportsAreDiscarded_AndNotReplayedToALaterDisplay()
    {
        var reporter = new SwitchableProgressReporter();
        reporter.Start("Reading projects", 3);
        reporter.Advance();
        reporter.Complete();
        IProgressReporter display = Substitute.For<IProgressReporter>();

        reporter.Attach(display);
        display.ReceivedCalls().ShouldBeEmpty();
        reporter.Advance();

        display.Received(1).Advance();
        display.Received(0).Start(Arg.Any<string>(), Arg.Any<int>());
        display.Received(0).Complete();
    }

    [Fact]
    public void WhenAttached_ReportsReachTheDisplay()
    {
        var reporter = new SwitchableProgressReporter();
        IProgressReporter display = Substitute.For<IProgressReporter>();
        reporter.Attach(display);

        reporter.Start("Writing filters", 2);
        reporter.Advance();
        reporter.Complete();

        display.Received(1).Start("Writing filters", 2);
        display.Received(1).Advance();
        display.Received(1).Complete();
    }

    [Fact]
    public void AfterDetach_ReportsNoLongerReachTheDisplay()
    {
        var reporter = new SwitchableProgressReporter();
        IProgressReporter display = Substitute.For<IProgressReporter>();
        reporter.Attach(display);
        reporter.Detach();

        reporter.Advance();

        display.DidNotReceiveWithAnyArgs().Advance();
    }

    [Fact]
    public void RunAttached_DetachesTheDisplayWhenTheWorkThrows()
    {
        var reporter = new SwitchableProgressReporter();
        IProgressReporter display = Substitute.For<IProgressReporter>();

        Should.Throw<InvalidOperationException>(() => reporter.RunAttached<int>(display, () => throw new InvalidOperationException()));

        reporter.Advance();
        display.DidNotReceiveWithAnyArgs().Advance();
    }

    [Fact]
    public void Advance_FromManyThreads_ForwardsEveryStep()
    {
        var reporter = new SwitchableProgressReporter();
        var counter = new CountingReporter();
        reporter.Attach(counter);

        Parallel.For(0, 10_000, _ => reporter.Advance());

        Volatile.Read(ref counter.Steps).ShouldBe(10_000);
    }

    private sealed class CountingReporter : IProgressReporter
    {
        public int Steps;

        public void Start(string phase, int total)
        {
        }

        public void Advance()
        {
            Interlocked.Increment(ref Steps);
        }

        public void Complete()
        {
        }
    }
}
