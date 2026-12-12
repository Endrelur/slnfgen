using Xunit;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Runs work on a worker and waits for it for a bounded time, so that a slow or endless operation fails a test instead of
/// hanging the run. The bound is generous: it catches a regression of minutes, not a slow runner.
/// </summary>
internal static class WithinBound
{
    /// <summary>
    /// Runs the work and tells whether it finished within the bound. The work may store its result in a variable of the caller.
    /// </summary>
    /// <param name="work">The work to run.</param>
    /// <param name="seconds">The bound, in seconds.</param>
    /// <returns>True when the work finished within the bound.</returns>
    public static async Task<bool> FinishesAsync(Action work, int seconds)
    {
        try
        {
            await Task.Run(work, TestContext.Current.CancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(seconds), TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }
}
