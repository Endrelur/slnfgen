using SlnfGen.Benchmarks.Support;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Runs each phase of one generate run once, in a fresh process, and prints the time and the allocated bytes of each phase.
/// This is the cold counterpart of the benchmarks: it includes the JIT compilation that a single CLI run pays.
/// </summary>
internal static class ColdPhaseProbe
{
    /// <summary>
    /// Runs the phases for one fixture and prints one line per phase: name, milliseconds, and allocated bytes.
    /// </summary>
    /// <param name="repo">The fixture name, such as sdk.</param>
    public static void Run(string repo)
    {
        var clock = new PhaseClock();
        FixtureSolution fixture = FixtureFiles.Get(repo);
        string configPath = BenchmarkWorkspace.WriteStandardConfig(fixture);

        var reads = ColdReadPhases.Run(fixture, configPath, clock);
        IReadOnlyList<SolutionFilter> filters = ColdSelectionPhases.Run(reads, clock);
        ColdWritePhase.Run(filters, configPath, clock);

        var runner = new GenerateRunner(configPath);
        GenerationReport report = runner.Run(parallelism: 1);
        clock.Mark("full run (in process, cold)");
        _ = runner.Run(parallelism: 1);
        clock.Mark("full run (in process, second call)");
        ColdRenderPhase.Run(report, clock);
    }
}
