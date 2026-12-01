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
    /// Checks that a fixture's generate run stays within the budget, and prints the measured numbers either way.
    /// </summary>
    /// <param name="repositoryName">The fixture, such as sdk.</param>
    public static void StaysWithinBudget(string repositoryName)
    {
        using var scenario = RepositoryScenario.Open(repositoryName);
        var measurement = new GenerateMeasurement(scenario.ConfigPath);
        MeasurementSamples samples = measurement.Measure(RegressionBudget.WarmUpRuns, RegressionBudget.MeasuredRuns);
        string measured = Describe(repositoryName, samples);
        Console.WriteLine(measured);

        FixturePerformance? baseline = scenario.Pin.Performance;
        if (baseline is null)
        {
            Assert.Fail($"fixtures.json has no performance baseline for '{repositoryName}'. Record one from this output: {measured}");
            return;
        }

        long allocationLimit = (long)(baseline.AllocatedBytes * RegressionBudget.AllocationFactor);
        double timeLimit = baseline.WallMilliseconds * RegressionBudget.TimeFactor;
        string message = measured + Environment.NewLine + Baseline(baseline);
        samples.MedianAllocatedBytes.ShouldBeLessThanOrEqualTo(allocationLimit, message);
        samples.MedianWallMilliseconds.ShouldBeLessThanOrEqualTo(timeLimit, message);
    }

    private static string Describe(string repositoryName, MeasurementSamples samples)
    {
        return $"{repositoryName}: median allocated {samples.MedianAllocatedBytes} bytes over {samples.AllocatedBytes.Length} runs "
            + $"(samples {string.Join(", ", samples.AllocatedBytes)}); median wall {samples.MedianWallMilliseconds:F1} ms "
            + $"(samples {string.Join(", ", samples.WallMilliseconds.Select(ms => ms.ToString("F1", CultureInfo.InvariantCulture)))}).";
    }

    private static string Baseline(FixturePerformance baseline)
    {
        return $"Baseline: {baseline.AllocatedBytes} bytes (limit x{RegressionBudget.AllocationFactor}), "
            + $"{baseline.WallMilliseconds:F1} ms (limit x{RegressionBudget.TimeFactor}). Machine: {baseline.Machine}.";
    }
}
