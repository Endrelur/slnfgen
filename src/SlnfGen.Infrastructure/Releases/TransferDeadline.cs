using SlnfGen.Domain.Results;
using System.Globalization;

namespace SlnfGen.Infrastructure.Releases;

/// <summary>
/// The total time of one release request. The deadline is linked to the cancellation of the run, so a user who cancels is
/// still reported as cancelled, and a deadline that passes is reported as a timeout that names the limit.
/// </summary>
internal sealed class TransferDeadline(TimeSpan limit, CancellationToken runToken) : IDisposable
{
    private readonly CancellationToken runCancellation = runToken;
    private readonly TimeSpan timeLimit = limit;
    private readonly CancellationTokenSource source = CreateSource(limit, runToken);

    /// <summary>
    /// Gets the token that the reads of the request observe. It is cancelled by the run and by the deadline.
    /// </summary>
    public CancellationToken Token => source.Token;

    /// <summary>
    /// Replaces a failure that the deadline caused with the timeout error. A success, a cancelled run and a failure that
    /// happened before the deadline pass through unchanged.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="outcome">The outcome of the request.</param>
    /// <returns>The outcome, or the timeout failure.</returns>
    public Result<T> Apply<T>(Result<T> outcome)
    {
        if (outcome.IsSuccess || runCancellation.IsCancellationRequested || !source.IsCancellationRequested)
        {
            return outcome;
        }

        return Result.Failure<T>(new Error(
            Code: ErrorCode.UpdateFeedUnreachable,
            Message: $"The release download timed out after {DescribeLimit()}. Nothing was changed. Try again.",
            Path: null));
    }

    /// <summary>
    /// Releases the timer of the deadline.
    /// </summary>
    public void Dispose()
    {
        source.Dispose();
    }

    private static CancellationTokenSource CreateSource(TimeSpan limit, CancellationToken runToken)
    {
        var linked = CancellationTokenSource.CreateLinkedTokenSource(runToken);
        linked.CancelAfter(limit);
        return linked;
    }

    private string DescribeLimit()
    {
        long milliseconds = (long)timeLimit.TotalMilliseconds;
        string seconds = milliseconds % 1000 == 0
            ? (milliseconds / 1000).ToString(CultureInfo.InvariantCulture)
            : (milliseconds / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
        return milliseconds == 1000 ? $"{seconds} second" : $"{seconds} seconds";
    }
}
