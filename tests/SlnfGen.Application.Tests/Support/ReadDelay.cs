using System.Security.Cryptography;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Pauses a project read for a random time, so that a parallel run finishes its reads out of order.
/// </summary>
internal static class ReadDelay
{
    /// <summary>
    /// Sleeps for a random number of milliseconds up to the maximum, and returns at once when the maximum is zero.
    /// </summary>
    /// <param name="maxMilliseconds">The longest pause, in milliseconds.</param>
    public static void Apply(int maxMilliseconds)
    {
        if (maxMilliseconds <= 0)
        {
            return;
        }

        Thread.Sleep(RandomNumberGenerator.GetInt32(maxMilliseconds + 1));
    }
}
