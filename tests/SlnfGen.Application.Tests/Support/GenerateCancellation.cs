using NSubstitute;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Sets up a generate run that is cancelled while it writes, so that a test can check where the run stops.
/// </summary>
internal static class GenerateCancellation
{
    /// <summary>
    /// Cancels the run from inside the first filter write, so that the run can be checked at the point where it stops.
    /// </summary>
    /// <param name="bench">The bench whose filter store answers the writes.</param>
    /// <param name="cancellation">The source to cancel when the first write starts.</param>
    /// <returns>The paths of the filters that the store was asked to write, in order.</returns>
    public static List<string> CancelDuringFirstWrite(GenerateTestBench bench, CancellationTokenSource cancellation)
    {
        List<string> requestedPaths = [];
        bench.FilterStore
            .Write(Arg.Any<string>(), Arg.Any<SolutionFilter>())
            .Returns(call =>
            {
                requestedPaths.Add(call.ArgAt<string>(0));
                cancellation.Cancel();
                return Result.Success(WriteOutcome.Written);
            });
        return requestedPaths;
    }
}
