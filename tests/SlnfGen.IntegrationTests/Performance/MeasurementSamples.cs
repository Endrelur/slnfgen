namespace SlnfGen.IntegrationTests.Performance;

/// <summary>
/// The recorded runs of one measurement, with the median of each measured quantity.
/// </summary>
/// <param name="AllocatedBytes">The bytes allocated by every thread of the process during each recorded run.</param>
/// <param name="WallMilliseconds">The wall time of each recorded run, in milliseconds.</param>
internal sealed record MeasurementSamples(long[] AllocatedBytes, double[] WallMilliseconds)
{
    /// <summary>
    /// Gets the median allocated bytes over the recorded runs.
    /// </summary>
    public long MedianAllocatedBytes => (long)Median(AllocatedBytes.Select(bytes => (double)bytes).ToArray());

    /// <summary>
    /// Gets the median wall time over the recorded runs, in milliseconds.
    /// </summary>
    public double MedianWallMilliseconds => Median(WallMilliseconds);

    private static double Median(double[] values)
    {
        double[] sorted = [.. values.Order()];
        int middle = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}
