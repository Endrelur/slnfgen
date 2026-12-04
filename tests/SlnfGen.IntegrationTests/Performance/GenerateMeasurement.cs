using Microsoft.Extensions.DependencyInjection;
using SlnfGen.Cli.Composition;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Results;
using System.Diagnostics;

namespace SlnfGen.IntegrationTests.Performance;

/// <summary>
/// Runs the generate pipeline in process, through the composition the program uses, and measures what one run allocates on
/// every thread of the process and how long it takes. Only the first warm-up run writes the filter files; later runs find
/// them unchanged, which is the steady state of a repeated run.
/// </summary>
/// <param name="configPath">The configuration file of the fixture.</param>
/// <param name="collectEvidence">True to collect the evidence of the findings, as a run with a JSON report does.</param>
internal sealed class GenerateMeasurement(string configPath, bool collectEvidence = false)
{
    private readonly IGenerateFiltersUseCase useCase = new ServiceCollection()
        .AddSlnfGen()
        .BuildServiceProvider()
        .GetRequiredService<IGenerateFiltersUseCase>();

    /// <summary>
    /// Runs the warm-up runs, then the measured runs, and records each run's allocated bytes and wall time.
    /// </summary>
    /// <param name="warmUpRuns">Runs that are not recorded.</param>
    /// <param name="measuredRuns">Runs that are recorded.</param>
    /// <param name="parallelism">The number of project reading workers, as the request states them.</param>
    /// <returns>The samples of the measured runs.</returns>
    public MeasurementSamples Measure(int warmUpRuns, int measuredRuns, int parallelism)
    {
        for (int run = 0; run < warmUpRuns; run++)
        {
            RunOnce(parallelism);
        }

        long[] allocatedBytes = new long[measuredRuns];
        double[] wallMilliseconds = new double[measuredRuns];
        for (int run = 0; run < measuredRuns; run++)
        {
            // Precise: the count is taken after a collection, so garbage from earlier runs is not counted as new.
            long allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
            long startedAt = Stopwatch.GetTimestamp();
            RunOnce(parallelism);
            wallMilliseconds[run] = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
            allocatedBytes[run] = GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore;
        }

        return new MeasurementSamples(allocatedBytes, wallMilliseconds);
    }

    private void RunOnce(int parallelism)
    {
        var request = new GenerateRequest(
            ConfigPath: configPath,
            DryRun: false,
            ShowDiff: false,
            CheckOnly: false,
            Parallelism: parallelism,
            CollectEvidence: collectEvidence);
        Result<GenerationReport> result = useCase.Execute(request, CancellationToken.None);
        if (!result.TryGetValue(out GenerationReport? report) || report.Filters.Count == 0)
        {
            throw new InvalidOperationException($"The generate run failed for '{configPath}'.");
        }
    }
}
