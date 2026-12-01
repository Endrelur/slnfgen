using System.Diagnostics;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Times the phases of one cold run and prints the elapsed time and the bytes allocated on this thread for each phase.
/// </summary>
internal sealed class PhaseClock
{
    private readonly Stopwatch timer = Stopwatch.StartNew();
    private long allocatedMark = GC.GetAllocatedBytesForCurrentThread();

    /// <summary>
    /// Prints the phase that ended now and starts timing the next one.
    /// </summary>
    /// <param name="phase">The name of the phase that ended.</param>
    public void Mark(string phase)
    {
        long now = GC.GetAllocatedBytesForCurrentThread();
        Console.WriteLine($"{phase}\t{timer.Elapsed.TotalMilliseconds:F2}\t{now - allocatedMark}");
        allocatedMark = now;
        timer.Restart();
    }
}
