using System.Diagnostics;

namespace SlnfGen.Cli.Timing;

/// <summary>
/// Measures a piece of work and records how long it took, so that each timing decorator stays one line of logic.
/// </summary>
internal static class RunTimingRecorderExtensions
{
    /// <summary>
    /// Runs the work, records its duration and returns what the work returned.
    /// </summary>
    /// <typeparam name="TResult">The type the work returns.</typeparam>
    /// <param name="recorder">Receives the duration.</param>
    /// <param name="work">The work to measure.</param>
    /// <returns>The value that the work returned.</returns>
    public static TResult Measure<TResult>(this IRunTimingRecorder recorder, Func<TResult> work)
    {
        long startTimestamp = Stopwatch.GetTimestamp();
        TResult result = work();
        recorder.Record(Stopwatch.GetElapsedTime(startTimestamp));
        return result;
    }
}
