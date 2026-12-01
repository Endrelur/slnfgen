using Shouldly;
using SlnfGen.IntegrationTests.Support;
using System.Globalization;
using Xunit;

namespace SlnfGen.IntegrationTests.Performance;

/// <summary>
/// Runs one fixture's generate pipeline in process and checks its median allocation and wall time against the baseline
/// recorded in fixtures.json.
/// </summary>
internal static class GenerateBudgetChecks
{
    /// <summary>
    /// Checks that a fixture's generate run stays within the budget for one worker count, and prints the measured numbers
    /// either way.
    /// </summary>
    /// <param name="repositoryName">The fixture, such as sdk.</param>
    /// <param name="workers">The number of project reading workers: one for the single-thread guard, four for the parallel one.</param>
    public static void StaysWithinBudget(string repositoryName, int workers)
    {
        using var scenario = RepositoryScenario.Open(repositoryName);
        var measurement = new GenerateMeasurement(scenario.ConfigPath);
        MeasurementSamples samples = measurement.Measure(
            RegressionBudget.WarmUpRuns,
            RegressionBudget.MeasuredRuns,
            parallelism: workers);
        string measured = Describe(repositoryName, workers, samples);
        Console.WriteLine(measured);

        FixturePerformance? baseline = BaselineFor(scenario.Pin, workers);
        if (baseline is null)
        {
            Assert.Fail($"fixtures.json has no {Label(workers)} performance baseline for '{repositoryName}'. "
                + $"Record one from this output: {measured}");
            return;
        }

        long allocationLimit = (long)(baseline.AllocatedBytes * RegressionBudget.AllocationFactor);
        double timeLimit = baseline.WallMilliseconds * RegressionBudget.TimeFactor;
        string message = measured + Environment.NewLine + Baseline(baseline, allocationLimit, timeLimit);
        samples.MedianAllocatedBytes.ShouldBeLessThanOrEqualTo(allocationLimit, message);
        samples.MedianWallMilliseconds.ShouldBeLessThanOrEqualTo(timeLimit, message);
    }

    private static FixturePerformance? BaselineFor(FixturePin pin, int workers)
    {
        return workers == RegressionBudget.SingleThreadWorkers ? pin.Performance : pin.ParallelPerformance;
    }

    private static string Label(int workers)
    {
        return workers == RegressionBudget.SingleThreadWorkers ? "single-thread" : $"parallel {workers}";
    }

    private static string Describe(string repositoryName, int workers, MeasurementSamples samples)
    {
        string allocatedSamples = string.Join(", ", samples.AllocatedBytes);
        string wallSamples = string.Join(
            ", ",
            samples.WallMilliseconds.Select(ms => ms.ToString("F1", CultureInfo.InvariantCulture)));
        return $"{repositoryName} ({Label(workers)}): median allocated {samples.MedianAllocatedBytes} bytes over "
            + $"{samples.AllocatedBytes.Length} runs (samples {allocatedSamples}); median wall "
            + $"{samples.MedianWallMilliseconds:F1} ms (samples {wallSamples}).";
    }

    private static string Baseline(FixturePerformance baseline, long allocationLimit, double timeLimit)
    {
        return $"Baseline: {baseline.AllocatedBytes} bytes, limit {allocationLimit} bytes (x{RegressionBudget.AllocationFactor}); "
            + $"{baseline.WallMilliseconds:F1} ms, limit {timeLimit:F1} ms (x{RegressionBudget.TimeFactor}). "
            + $"Machine: {baseline.Machine}.";
    }
}
