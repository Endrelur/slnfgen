using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Cli.Timing;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Results;
using Xunit;

namespace SlnfGen.Cli.Tests.Timing;

/// <summary>
/// Checks that the doctor timing decorator records a duration and returns the result of the run unchanged.
/// </summary>
public sealed class TimedDoctorUseCaseTests
{
    [Fact]
    public void TimedDoctor_ReturnsTheInnerResultAndRecordsADuration()
    {
        var expected = Result.Success(new DoctorReport([]));
        RunTimings timings = new();
        var decorator = new TimedDoctorUseCase(TimingFixtures.DoctorReturning(expected), timings);

        Result<DoctorReport> result = decorator.Execute(new DoctorRequest("slnfgen.json"), CancellationToken.None);

        result.ShouldBeSameAs(expected);
        timings.LastRun.ShouldNotBeNull();
    }
}
