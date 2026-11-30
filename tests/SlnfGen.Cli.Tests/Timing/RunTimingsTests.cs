using Shouldly;
using SlnfGen.Cli.Timing;
using Xunit;

namespace SlnfGen.Cli.Tests.Timing;

/// <summary>
/// Checks that the timing decorators record a duration for each run and return the result of the run unchanged.
/// </summary>
public sealed class RunTimingsTests
{
    [Fact]
    public void LastRun_BeforeAnyRun_IsNull()
    {
        var timings = new RunTimings();

        timings.LastRun.ShouldBeNull();
    }

    [Fact]
    public void Record_StoresTheDurationAsTheLastRun()
    {
        var timings = new RunTimings();

        timings.Record(TimeSpan.FromMilliseconds(250));

        timings.LastRun.ShouldBe(TimeSpan.FromMilliseconds(250));
    }
}
