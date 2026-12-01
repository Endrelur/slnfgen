using System.Globalization;

namespace SlnfGen.Infrastructure.ErrorMapping;

/// <summary>
/// Writes a time limit for a message, such as <c>10 seconds</c> or <c>0.5 seconds</c>.
/// </summary>
internal static class TimeLimitText
{
    private const long MillisecondsPerSecond = 1000;

    /// <summary>
    /// Writes a time limit in seconds, with the word in the singular only for exactly one second.
    /// </summary>
    /// <param name="limit">The time limit.</param>
    /// <returns>The limit as text, such as <c>60 seconds</c>.</returns>
    public static string Describe(TimeSpan limit)
    {
        long milliseconds = (long)limit.TotalMilliseconds;
        string seconds = milliseconds % MillisecondsPerSecond == 0
            ? (milliseconds / MillisecondsPerSecond).ToString(CultureInfo.InvariantCulture)
            : (milliseconds / (double)MillisecondsPerSecond).ToString("0.###", CultureInfo.InvariantCulture);
        return milliseconds == MillisecondsPerSecond ? $"{seconds} second" : $"{seconds} seconds";
    }
}
