using NSubstitute;
using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Cli.Timing;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Results;
using Xunit;

namespace SlnfGen.Cli.Tests.Timing;

/// <summary>
/// Checks that the generate timing decorator records a duration and returns the result of the run unchanged.
/// </summary>
public sealed class TimedGenerateUseCaseTests
{
    private static readonly GenerationReport EmptyReport = new([], [], HasDrift: false);

    [Fact]
    public void TimedGenerate_ReturnsTheInnerResultAndRecordsADuration()
    {
        var expected = Result.Success(EmptyReport);
        RunTimings timings = new();
        var decorator = new TimedGenerateFiltersUseCase(TimingFixtures.GenerateReturning(expected), timings);

        Result<GenerationReport> result = decorator.Execute(TimingFixtures.GenerateRequestFor(), CancellationToken.None);

        result.ShouldBeSameAs(expected);
        timings.LastRun.ShouldNotBeNull();
    }

    [Fact]
    public void TimedGenerate_PassesTheRequestToTheInnerUseCase()
    {
        IGenerateFiltersUseCase inner = TimingFixtures.GenerateReturning(Result.Success(EmptyReport));
        var decorator = new TimedGenerateFiltersUseCase(inner, new RunTimings());
        GenerateRequest request = TimingFixtures.GenerateRequestFor("configs/x.json");

        decorator.Execute(request, CancellationToken.None);

        inner.Received(1).Execute(request, CancellationToken.None);
    }
}
